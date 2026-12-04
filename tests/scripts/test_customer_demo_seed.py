"""Offline integrity and failure-path tests; no DB, Docker or package dependency."""
import copy
import datetime as dt
import importlib.util
import json
import pathlib
import re
import unittest

ROOT = pathlib.Path(__file__).resolve().parents[2]
SPEC = importlib.util.spec_from_file_location('customer_seed', ROOT / 'scripts/database/seeds/customer-demo/compile_seed.py')
seed = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(seed)


def contract_prices(compiler):
    """Controlled port results for binding tests, not a pricing implementation/oracle.

    Real calculator execution is covered separately by the offline PS Preview.
    """
    result = {}
    for p in compiler.pricing_probes():
        record = compiler.index['bookings'].get(p['key']) or compiler.index['sessions'][p['key']]
        result[p['key']] = dict(AppliedTariffId=p['tariffId'], AppliedPolicyVersion=p['revision'], Currency='VND',
            LocalEntryTime=p['entry'], LocalExitTime=p['exit'], FinalAmountVnd=record.get('amount', record.get('base')),
            InvoiceRoundedMinutes=60 if p['key'] in compiler.index['bookings'] else 118,
            BilledMinutes=60 if p['key'] in compiler.index['bookings'] else 118,
            AppliedTariffName=p['tariffName'], FreeParkingGraceMinutes=p['grace'])
    return result


class CustomerDemoSeedTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.manifest = json.loads((seed.HERE / 'manifest.json').read_text(encoding='utf-8'))
        cls.compiled = seed.Compiler(copy.deepcopy(cls.manifest))
        cls.compiled.compile(contract_prices(cls.compiled))

    def changed(self, edit, expected):
        manifest = copy.deepcopy(self.manifest)
        edit(manifest)
        with self.assertRaisesRegex(ValueError, expected):
            seed.Compiler(manifest)

    def test_uuid_namespace_is_isolated_and_stable(self):
        self.assertEqual(seed.ident('example'), seed.ident('example'))
        self.assertNotEqual(seed.ident('example'), seed.ident('Example'))
        self.assertEqual(str(seed.NAMESPACE), self.manifest['namespace'])

    def test_vietnam_workbook_wall_clock_is_converted_once(self):
        c = seed.Compiler()
        self.assertEqual(c.time('2026-08-05T10:00:00Z'), '2026-08-05T03:00:00Z')
        self.assertEqual(c.relative(), '2026-12-02T17:00:00Z')
        c = seed.Compiler(reference='2026-12-04T09:00:00+07:00')
        self.assertEqual(c.relative(), '2026-12-04T02:00:00Z')
        self.assertEqual(c.time('2026-08-05T10:00:00Z'), '2026-08-06T03:00:00Z')

    def test_history_hours_are_stable_while_live_reference_remains_exact(self):
        morning = seed.Compiler(reference='2026-12-04T08:07:00+07:00')
        night = seed.Compiler(reference='2026-12-04T23:59:59+07:00')
        self.assertEqual(morning.time('2026-08-05T14:00:00Z'), '2026-08-06T07:00:00Z')
        self.assertEqual(morning.time('2026-08-05T14:00:00Z'), night.time('2026-08-05T14:00:00Z'))
        self.assertNotEqual(morning.relative(), night.relative())
        for c in (morning, night):
            self.assertEqual(c.live[0]['entry'], seed.utc(c.reference - dt.timedelta(minutes=90)))
            self.assertEqual(c.relative(240), seed.utc(c.reference + dt.timedelta(minutes=240)))

    def test_rebase_uses_vietnam_midnight_instead_of_utc_midnight(self):
        before = seed.Compiler(reference='2026-12-03T16:59:59Z')
        after = seed.Compiler(reference='2026-12-03T17:00:00Z')
        self.assertEqual(before.history_shift_days, 0)
        self.assertEqual(after.history_shift_days, 1)
        a = dt.datetime.fromisoformat(before.time('2026-08-05T10:00:00Z').replace('Z', '+00:00'))
        b = dt.datetime.fromisoformat(after.time('2026-08-05T10:00:00Z').replace('Z', '+00:00'))
        self.assertEqual(b-a, dt.timedelta(days=1))

    def test_reference_offsets_for_the_same_instant_produce_the_same_rebase(self):
        a = seed.Compiler(reference='2026-12-04T00:15:00+07:00')
        b = seed.Compiler(reference='2026-12-03T17:15:00Z')
        self.assertEqual(a.time('2026-08-05T14:00:00Z'), b.time('2026-08-05T14:00:00Z'))
        self.assertEqual(a.live, b.live)

    def test_all_reviewed_tariff_probe_hours_survive_rebase(self):
        baseline = seed.Compiler().pricing_probes()
        for reference in ('2026-12-04T08:07:00+07:00', '2026-12-04T23:59:59+07:00',
                          '2027-01-01T00:00:00+07:00', '2028-02-29T09:00:00+07:00'):
            shifted = seed.Compiler(reference=reference).pricing_probes()
            self.assertEqual(len(baseline), len(shifted))
            for old, new in zip(baseline, shifted):
                self.assertEqual(old['key'], new['key'])
                for key in ('entry', 'exit'):
                    t1 = dt.datetime.fromisoformat(old[key].replace('Z', '+00:00')).astimezone(seed.VN)
                    t2 = dt.datetime.fromisoformat(new[key].replace('Z', '+00:00')).astimezone(seed.VN)
                    self.assertEqual(t1.timetz(), t2.timetz())

    def test_monthly_expiry_clamps_month_end_and_leap_year(self):
        c = seed.Compiler()
        for wall, end in (('2027-01-31T08:00:00Z', '2027-02-28T01:00:00Z'),
                          ('2028-01-31T08:00:00Z', '2028-02-29T01:00:00Z'),
                          ('2026-12-31T08:00:00Z', '2027-01-31T01:00:00Z')):
            self.assertEqual(c.subscription_end(dict(start=wall)), end)

    def test_month_boundary_keeps_policy_history_and_current_passes_consistent(self):
        for reference in ('2026-12-31T23:59:59+07:00', '2027-01-01T00:00:00+07:00',
                          '2028-02-29T00:00:00+07:00'):
            c = seed.Compiler(reference=reference)
            c.compile(contract_prices(c))
            now = seed.utc(c.reference)
            passes = c.rows['04-operations']['subscribed_vehicles']['rows']
            self.assertEqual(sum(p['active_at'] <= now < p['expire_at'] for p in passes), 70)
            policies = c.rows['04-operations']['operational_policies']['rows']
            current = [p for p in policies if p['is_active'] and p['effective_from'] <= now and
                       (p['effective_until'] is None or now < p['effective_until'])]
            self.assertEqual(len(current), 11)
            self.assertEqual(len(c.history_bindings()), 612)

    def test_naive_reference_is_rejected(self):
        with self.assertRaisesRegex(ValueError, 'timezone'):
            seed.Compiler(reference='2026-12-03T09:00:00')

    def test_monthly_expiry_uses_calendar_month_after_rebase(self):
        c = seed.Compiler(reference='2026-12-17T16:00:00+07:00')
        sub = c.data['subscriptions'][1]
        start = dt.datetime.fromisoformat(c.time(sub['start']).replace('Z', '+00:00')).astimezone(seed.VN)
        end = dt.datetime.fromisoformat(c.subscription_end(sub).replace('Z', '+00:00')).astimezone(seed.VN)
        self.assertEqual(end.month, start.month % 12 + 1)
        self.assertEqual((start.hour, start.minute), (end.hour, end.minute))

    def test_real_glb_bays_match_every_reviewed_site(self):
        self.assertEqual(len(seed.Compiler().verify_models()), 2)

    def test_duplicate_uuid_is_rejected(self):
        self.changed(lambda d: d['slots'][1].update(uuid=d['slots'][0]['uuid']), 'Duplicate/invalid UUID')

    def test_cross_site_slot_is_rejected(self):
        self.changed(lambda d: d['sessions'][0].update(slot='VDK-S001'), 'Cross-site slot')

    def test_cross_site_unit_is_rejected(self):
        self.changed(lambda d: d['slots'][0].update(unit=d['units'][4]['key']), 'Slot/unit')

    def test_vehicle_owner_mismatch_is_rejected(self):
        self.changed(lambda d: d['sessions'][0].update(driver='DRV-07'), 'Vehicle ownership')

    def test_operator_scope_mismatch_is_rejected(self):
        self.changed(lambda d: d['ops'][0].update(actor='OP-02'), 'actor outside')

    def test_overlapping_vehicle_visit_is_rejected(self):
        def edit(d):
            first, second = d['sessions'][0], d['sessions'][1]
            second.update(vehicle=first['vehicle'], driver=first['driver'], entry=first['entry'], exit=first['exit'])
        self.changed(edit, 'Payment ownership|Overlapping')

    def test_refund_cannot_exceed_collection(self):
        self.changed(lambda d: d['refunds'][0].update(amount=999999999), 'Refund exceeds')

    def test_temporal_policy_gap_is_rejected(self):
        self.changed(lambda d: d['policies'][0].update(to='2026-08-14T00:00:00Z'), 'gap/overlap|effective reservation policy')

    def test_wrong_effective_policy_is_rejected(self):
        self.changed(lambda d: d['bookings'][0].update(policy='POL-VDK-01'), 'effective reservation policy')

    def test_pass_price_mismatch_is_rejected(self):
        self.changed(lambda d: d['subscriptions'][0].update(price=1), 'Pass plan/price')

    def test_payment_cannot_reference_another_driver_booking(self):
        self.changed(lambda d: d['payments'][14].update(ref='RES-SGC-002'), 'Payment ownership/reference')

    def test_missing_pricing_result_fails_closed(self):
        c = seed.Compiler()
        prices = contract_prices(c)
        prices.pop(next(iter(prices)))
        with self.assertRaisesRegex(ValueError, 'probe keys'):
            c.compile(prices)

    def test_wrong_pricing_timezone_fails_closed(self):
        c = seed.Compiler()
        prices = contract_prices(c)
        prices['RES-SGC-001']['LocalEntryTime'] = '2026-08-05T03:00:00+07:00'
        with self.assertRaisesRegex(ValueError, 'timestamps differ'):
            c.compile(prices)

    def test_reviewed_counts_and_closed_financial_chains(self):
        c = self.compiled
        self.assertEqual(len(c.rows['01-user']['accounts']['rows']), 28)
        self.assertEqual(len(c.rows['04-operations']['reservations']['rows']), 600)
        self.assertEqual(len(c.rows['04-operations']['parking_sessions']['rows']), 612)
        self.assertEqual(len(c.rows['04-operations']['slot_allocations']['rows']), 712)
        self.assertEqual(len(c.rows['03-payment']['payment_orders']['rows']), 1300)
        self.assertEqual(len(c.rows['03-payment']['invoices']['rows']), 1250)
        self.assertEqual(len(c.rows['03-payment']['refund_requests']['rows']), 200)
        self.assertEqual(len(c.rows['05-notification']['central_audit_projections']['rows']), 5730)

    def test_subscription_workflow_and_entitlement_use_same_id(self):
        c = self.compiled
        requests = {r['id'] for r in c.rows['04-operations']['pass_subscription_requests']['rows']}
        self.assertEqual({r['subscription_id'] for r in c.rows['04-operations']['subscribed_vehicles']['rows']}, requests)

    def test_owner_publication_evidence_matches_runtime_onboarding_contract(self):
        c = self.compiled
        owners = {a['user_id']: a for a in c.rows['01-user']['accounts']['rows'] if a['role_code'] == 'BUSINESS_OWNER'}
        for application in c.rows['01-user']['owner_applications']['rows']:
            self.assertEqual(application['id'], application['site_id'])
            self.assertEqual(application['id'], owners[application['user_id']]['tenant_id'])
            self.assertEqual(application['tenant_id'], application['site_id'])
            self.assertEqual(application['lot_setup']['totalSlots'], 48)
            self.assertEqual(application['status'], 'approved')

    def test_latest_released_allocation_is_the_final_slot(self):
        c = self.compiled
        allocations = c.rows['04-operations']['slot_allocations']['rows']
        for session in c.rows['04-operations']['parking_sessions']['rows']:
            own = [a for a in allocations if a['parking_session_id'] == session['id']]
            latest = max(own, key=lambda a: (a['created_at'], a['id']))
            self.assertEqual(latest['slot_id'], session['current_slot_id'])

    def compiled_invalid(self, edit, message):
        c = copy.deepcopy(self.compiled)
        edit(c)
        with self.assertRaisesRegex(ValueError, message):
            c.validate_rows()

    def test_walk_in_history_uses_registration_while_reservations_keep_account(self):
        bindings = self.compiled.history_bindings()
        walk = [b for b in bindings if b['classification'] == 'WALK_IN']
        booked = [b for b in bindings if b['classification'] == 'RESERVATION']
        self.assertEqual(len(walk), 212)
        self.assertEqual(sum(b['exitTime'] is None for b in walk), 12)
        self.assertTrue(all(b['sessionAccountId'] is None for b in walk))
        self.assertEqual(len(booked), 400)
        self.assertTrue(all(b['sessionAccountId'] == b['driverAccountId'] for b in booked))
        self.assertEqual(len(self.compiled.history_contract()['expected']), 612)
        self.assertEqual(len(self.compiled.history_contract()['drivers']), 7)

    def test_walk_in_account_is_rejected(self):
        def edit(c):
            s = next(s for s in c.rows['04-operations']['parking_sessions']['rows'] if s['reservation_id'] is None)
            s['account_id'] = c.aid('DRV-01')
        self.compiled_invalid(edit, 'Walk-in history must not bind')

    def test_walk_in_at_registration_start_is_rejected(self):
        def edit(c):
            s = next(s for s in c.rows['04-operations']['parking_sessions']['rows'] if s['reservation_id'] is None)
            v = next(v for v in c.rows['01-user']['vehicles']['rows'] if v['normalized_plate'] == s['normalized_plate'])
            v['created_at'] = s['entry_time']
        self.compiled_invalid(edit, 'registration period or owner')

    def test_walk_in_at_registration_end_is_rejected(self):
        def edit(c):
            s = next(s for s in c.rows['04-operations']['parking_sessions']['rows'] if s['reservation_id'] is None)
            v = next(v for v in c.rows['01-user']['vehicles']['rows'] if v['normalized_plate'] == s['normalized_plate'])
            v['deleted_at'] = s['entry_time']
        self.compiled_invalid(edit, 'registration period or owner')

    def test_walk_in_registration_cannot_move_to_another_driver(self):
        def edit(c):
            s = next(s for s in c.rows['04-operations']['parking_sessions']['rows'] if s['reservation_id'] is None)
            v = next(v for v in c.rows['01-user']['vehicles']['rows'] if v['normalized_plate'] == s['normalized_plate'])
            v['account_id'] = c.aid('DRV-07') if v['account_id'] != c.aid('DRV-07') else c.aid('DRV-01')
        self.compiled_invalid(edit, 'registration period or owner')

    def test_overlapping_foreign_registration_is_rejected_even_for_another_category(self):
        def edit(c):
            v = copy.deepcopy(c.rows['01-user']['vehicles']['rows'][0])
            v.update(id=seed.ident('ambiguous-registration'), account_id=c.aid('DRV-07'), vehicle_type='MOTORCYCLE')
            c.rows['01-user']['vehicles']['rows'].append(v)
        self.compiled_invalid(edit, 'Ambiguous history')

    def test_walk_in_checkout_cannot_move_payment_to_another_driver(self):
        def edit(c):
            s = next(s for s in c.rows['04-operations']['parking_sessions']['rows']
                     if s['reservation_id'] is None and s['checkout_payment_order_id'])
            order = next(p for p in c.rows['03-payment']['payment_orders']['rows'] if p['id'] == s['checkout_payment_order_id'])
            # Keep invoice's account consistent with the tampered order, so the
            # independent registration/checkout guard must detect the transfer.
            order['account_id'] = c.aid('DRV-07') if order['account_id'] != c.aid('DRV-07') else c.aid('DRV-01')
            for invoice in c.rows['03-payment']['invoices']['rows']:
                if invoice['payment_order_id'] == order['id']:
                    invoice['pricing_snapshot']['AccountId'] = order['account_id']
        self.compiled_invalid(edit, 'Checkout/order binding')

    def test_walk_in_fine_cannot_move_to_another_driver(self):
        self.compiled_invalid(lambda c: c.rows['04-operations']['session_fines']['rows'][0].update(
            account_id=c.aid('DRV-07')), 'Fine/history owner')

    def test_walk_in_appeal_cannot_move_to_another_driver(self):
        self.compiled_invalid(lambda c: c.rows['04-operations']['financial_appeals']['rows'][0].update(
            driver_account_id=c.aid('DRV-07')), 'Appeal/refund owner')

    def test_appeal_refund_cannot_use_another_collection(self):
        def edit(c):
            a = c.rows['04-operations']['financial_appeals']['rows'][0]
            r = next(r for r in c.rows['03-payment']['refund_requests']['rows'] if r['id'] == a['refund_request_id'])
            r['source_collection_id'] = next(t['id'] for t in c.rows['03-payment']['payment_transactions']['rows']
                if t['transaction_type'] == 'PAYMENT' and t['id'] != r['source_collection_id'])
        self.compiled_invalid(edit, 'Appeal/refund owner')

    def test_closed_walk_in_financial_attribution_survives_unbound_session(self):
        c = self.compiled
        sessions = {s['id']: s for s in c.rows['04-operations']['parking_sessions']['rows']}
        fines = {s['id']: s for s in c.rows['04-operations']['session_fines']['rows']}
        orders = {s['id']: s for s in c.rows['03-payment']['payment_orders']['rows']}
        appeals = c.rows['04-operations']['financial_appeals']['rows']
        self.assertEqual(len(appeals), 100)
        for a in appeals:
            s = sessions[a['session_id']]
            self.assertIsNone(s['account_id'])
            self.assertIsNone(s['reservation_id'])
            self.assertEqual(a['target_type'], 'PAID_CHECKOUT_FINE')
            self.assertEqual(a['refund_status_snapshot'], 'REFUND_COMPLETED')
            self.assertEqual(a['driver_account_id'], fines[a['session_fine_id']]['account_id'])
            self.assertEqual(a['driver_account_id'], orders[a['payment_order_id']]['account_id'])

    def test_policy_snapshots_use_numeric_minutes_and_canonical_bound_names(self):
        c = self.compiled
        for reservation in c.rows['04-operations']['reservations']['rows']:
            values = reservation['accepted_operational_policy_snapshot']['Values']
            # Current C# readers call JsonElement.GetInt32 (numeric strings fail).
            self.assertTrue(all(type(value) is int for value in values.values()))
            self.assertEqual(values['RESERVATION_PROTECTION_WINDOW'], 240)
        for policy in c.rows['04-operations']['operational_policies']['rows']:
            if not policy['site_id']:
                self.assertEqual(policy['override_bounds']['ARRIVAL_LATE_TOLERANCE'], {'minimum':15, 'maximum':30})

    def test_structure_history_uses_supported_type_changes_after_restrictions(self):
        c = self.compiled
        for operation in c.rows['02-facility']['structure_operations']['rows']:
            steps = operation['request']['steps']
            self.assertEqual(steps[0], steps[2])
            self.assertNotEqual(steps[0], steps[1])
            if operation['request']['type'] == 'SLOT_CHANGE':
                self.assertNotIn('features', steps[1])
                self.assertEqual(steps[1]['slotType'], 'VIP')
                case = c.get('ops', next(k for k,v in c.keys.items() if v == operation['id']))
                self.assertGreater(operation['created_at'], c.time(case['end']))

    def test_notifications_use_user_ids_instead_of_account_ids(self):
        c = self.compiled
        users = {a['user'] for a in c.data['accounts']}
        accounts = {a['account'] for a in c.data['accounts']}
        recipients = {n['recipient_id'] for n in c.rows['05-notification']['durable_notifications']['rows']}
        self.assertTrue(recipients <= users)
        self.assertFalse(recipients & accounts)

    def test_payment_history_contains_no_provider_verification_or_tokens(self):
        for tx in self.compiled.rows['03-payment']['payment_transactions']['rows']:
            self.assertIsNone(tx['provider_collection_reference'])
            self.assertIsNone(tx['provider_verified_at'])
            self.assertIsNone(tx['gateway_transaction_id'])
        self.assertNotIn('checkout_signing_bindings', self.compiled.rows['03-payment'])

    def test_refund_settlement_follows_appeal_decision(self):
        c = self.compiled
        refunds = {r['id']: r for r in c.rows['03-payment']['refund_requests']['rows']}
        for appeal in c.rows['04-operations']['financial_appeals']['rows']:
            self.assertGreaterEqual(refunds[appeal['refund_request_id']]['created_at'], appeal['decided_at'])

    def test_publication_is_last_phase(self):
        self.assertEqual(seed.PHASES[-1], ('06-publication', 'facility'))
        self.assertNotIn('facility_discovery_publications', self.compiled.rows['02-facility'])

    def test_check_and_verify_sql_are_read_only_without_temp_ddl(self):
        pack = self.compiled.rows['01-user']
        for mode in ('check', 'verify'):
            sql = seed.sql_for('01-user', 'user', pack, mode)
            self.assertTrue(sql.startswith('BEGIN READ ONLY;'))
            self.assertFalse(re.search(r'\b(INSERT|UPDATE|DELETE|CREATE|DROP|TRUNCATE)\b', sql))
            self.assertIn('Partial phase: refuse to repair missing rows', sql)

    def test_apply_never_updates_or_deletes_and_refuses_partial_phase(self):
        sql = seed.sql_for('01-user', 'user', self.compiled.rows['01-user'], 'apply')
        self.assertIn('IF present=0 THEN', sql)
        self.assertIn('LOCK TABLE', sql)
        self.assertIn('Partial phase', sql)
        self.assertFalse(re.search(r'\b(UPDATE|DELETE|TRUNCATE|DROP)\b', sql))
        self.assertNotIn('ON CONFLICT', sql)

    def test_untrusted_identifiers_are_rejected(self):
        pack = {'pk': 'id', 'columns': ['id);DROP TABLE users;--'], 'rows': []}
        with self.assertRaisesRegex(ValueError, 'column name'):
            seed.expected_query('users', pack)

    def test_sql_literals_do_not_close_the_procedure_block(self):
        pack = {'pk': 'id', 'columns': ['id', 'full_name'], 'rows': [dict(id=seed.ident('x'), full_name="O'Brien $seed$ '); DROP TABLE users; --")]}
        sql = seed.sql_for('test', 'user', {'users': pack}, 'apply')
        self.assertIn("O''Brien", sql)
        tag = re.search(r'DO (\$seed_[0-9a-f]+\$)', sql)[1]
        self.assertEqual(sql.count(tag), 2)

    def test_frozen_manifest_matches_workbook_provenance(self):
        p = json.loads((seed.HERE / 'provenance.json').read_text(encoding='utf-8'))
        self.assertEqual(p['manifestSha256'], seed.file_hash(seed.HERE / 'manifest.json'))

    def test_output_hash_changes_when_business_state_changes(self):
        before = seed.digest(self.compiled.rows)
        changed = copy.deepcopy(self.compiled.rows)
        changed['02-facility']['parking_sites']['rows'][0]['status'] = 'INACTIVE'
        self.assertNotEqual(before, seed.digest(changed))


if __name__ == '__main__':
    unittest.main()
