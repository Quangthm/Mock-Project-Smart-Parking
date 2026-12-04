"""Offline customer-demo compiler. Standard library only; never opens a DB/network.

The manifest is the frozen Excel proposal, not production financial evidence.
The PowerShell runner supplies calculations from the current Payment Domain DLL.
"""
from __future__ import annotations

import argparse
import calendar
import collections
import csv
import datetime as dt
import hashlib
import json
import pathlib
import re
import struct
import sys
import uuid

HERE = pathlib.Path(__file__).resolve().parent
ROOT = HERE.parents[3]
UTC = dt.timezone.utc
VN = dt.timezone(dt.timedelta(hours=7))
NAMESPACE = uuid.UUID('c9e7c27d-e6f8-5e64-9f55-73f0277aa031')
PASSWORD = '__CUSTOMER_DEMO_PASSWORD_HASH__'
DDL = {
    'user': ['01-user-access-service-db.sql'],
    'facility': ['02-facility-service-db.sql', '03a-parking-structure-ops-service-db.sql'],
    'operations': ['03b-reservation-operations-service-db.sql'],
    'payment': ['04-payment-pricing-service-db.sql'],
    'notification': ['05-notification-audit-service-db.sql'],
}
PHASES = [('01-user', 'user'), ('02-facility', 'facility'),
          ('03-payment', 'payment'), ('04-operations', 'operations'),
          ('05-notification', 'notification'), ('06-publication', 'facility')]
# SQL fragments are fixed source, never accepted from command-line/manifest text.
NATURAL_KEYS = {
    'users': ['lower(p.email)=lower(e.email) AND p.deleted_at IS NULL'],
    'tenants': ['p.code=e.code AND p.deleted_at IS NULL'],
    'owner_applications': ['p.user_id=e.user_id'],
    'vehicles': ['p.normalized_plate=e.normalized_plate AND p.deleted_at IS NULL'],
    'parking_sites': ['p.tenant_id=e.tenant_id AND upper(p.site_code)=upper(e.site_code) AND p.deleted_at IS NULL'],
    'spatial_units': ['p.site_id=e.site_id AND p.parent_id IS NOT DISTINCT FROM e.parent_id AND lower(p.name)=lower(e.name) AND p.deleted_at IS NULL'],
    'parking_slots': ['p.site_id=e.site_id AND upper(p.slot_code)=upper(e.slot_code) AND p.deleted_at IS NULL'],
    'spatial_unit_capacities': ['p.spatial_unit_id=e.spatial_unit_id AND p.vehicle_type=e.vehicle_type'],
    'slot_compatibilities': ['p.slot_id=e.slot_id AND p.vehicle_type=e.vehicle_type'],
    'structure_backup_policies': ['p.site_id=e.site_id AND p.unit_id IS NOT DISTINCT FROM e.unit_id AND p.vehicle_type=e.vehicle_type'],
    'tariffs': ['p.site_id=e.site_id AND p.vehicle_type=e.vehicle_type AND p.is_active AND p.deleted_at IS NULL'],
    'policy_revisions': ['p.policy_id=e.policy_id AND p.revision_number=e.revision_number'],
    'subscription_financial_terms': ['p.site_id=e.site_id AND p.plan_id=e.plan_id'],
    'subscription_financial_term_revisions': ['p.financial_term_id=e.financial_term_id AND p.revision_number=e.revision_number'],
    'payment_orders': ['p.order_code=e.order_code', 'p.idempotency_key=e.idempotency_key'],
    'invoices': ['p.invoice_number=e.invoice_number'],
    'refund_requests': ['p.idempotency_key=e.idempotency_key', 'p.collection_id=e.collection_id'],
    'parking_pass_plans': ['p.site_id=e.site_id AND p.product_type=e.product_type'],
    'parking_pass_plan_revisions': ['p.plan_id=e.plan_id AND p.revision_number=e.revision_number'],
    'reservation_quota_configs': ['p.tenant_id=e.tenant_id AND p.site_id=e.site_id AND p.vehicle_type=e.vehicle_type'],
    'reservation_requests': ['p.account_id=e.account_id AND p.operation=e.operation AND p.idempotency_key=e.idempotency_key'],
    'reservation_terms': ['p.accepted_request_id=e.accepted_request_id'],
    'reservations': ['p.request_id=e.request_id', 'p.payment_order_id=e.payment_order_id', 'p.collection_id=e.collection_id'],
    'subscribed_vehicles': ['p.transaction_id=e.transaction_id'],
    'pass_subscription_requests': ['p.account_id=e.account_id AND p.idempotency_key=e.idempotency_key', 'p.payment_order_id=e.payment_order_id'],
    'financial_appeals': ['p.appeal_number=e.appeal_number', 'p.driver_account_id=e.driver_account_id AND p.target_type=e.target_type AND p.target_id=e.target_id'],
    'durable_notifications': ['p.idempotency_key=e.idempotency_key'],
    'central_audit_projections': ['p.event_id=e.event_id'],
}


def canonical(value):
    return json.dumps(value, ensure_ascii=False, sort_keys=True, separators=(',', ':'))


def digest(value):
    return hashlib.sha256(canonical(value).encode()).hexdigest()


def file_hash(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def ident(key):
    return str(uuid.uuid5(NAMESPACE, key))


def require(ok, message):
    if not ok:
        raise ValueError(message)


def utc(value):
    return value.astimezone(UTC).isoformat(timespec='seconds').replace('+00:00', 'Z')


def schemas():
    """Read column contracts from checked-in DDL, not an authoritative database."""
    result = {}
    for service, names in DDL.items():
        tables = result.setdefault(service, {})
        for name in names:
            source = (ROOT / 'scripts/database/microservices' / name).read_text(encoding='utf-8-sig')
            for match in re.finditer(r'CREATE TABLE (?:IF NOT EXISTS )?([a-z_]+)\s*\((.*?)\n\);', source, re.S):
                columns = {}
                for line in split_definitions(match[2]):
                    field = re.match(r'([a-z_][a-z0-9_]*)\s+(?:UUID|TEXT|VARCHAR|INT|BIGINT|BOOLEAN|BOOL|JSONB|TIMESTAMPTZ|TSTZRANGE|DECIMAL|NUMERIC)\b', line, re.I)
                    if field:
                        columns[field[1]] = line.strip().rstrip(',')
                tables[match[1]] = columns
            for match in re.finditer(r'ALTER TABLE ([a-z_]+)\s+ADD COLUMN IF NOT EXISTS ([a-z_]+) ([^;]+);', source):
                tables.setdefault(match[1], {})[match[2]] = match[2] + ' ' + match[3]
    return result


def split_definitions(body):
    body = re.sub(r'--[^\n]*', '', body)
    parts, start, depth, quoted = [], 0, 0, False
    for i, char in enumerate(body):
        if char == "'":
            quoted = not quoted
        elif not quoted:
            if char == '(':
                depth += 1
            elif char == ')':
                depth -= 1
            elif char == ',' and depth == 0:
                parts.append(body[start:i].strip())
                start = i+1
    parts.append(body[start:].strip())
    return parts


class Compiler:
    def __init__(self, manifest=None, reference=None, include_live=True):
        self.data = manifest or json.loads((HERE / 'manifest.json').read_text(encoding='utf-8-sig'))
        require(self.data['namespace'] == str(NAMESPACE), 'Unexpected fixture namespace')
        # User PublicationEvidenceHandler enforces application.Id == tenant.Id == site.Id.
        # Keep workbook IDs as review evidence; compile the actual onboarding contract.
        for site in self.data['sites']:
            site.setdefault('workbookTenantId', site['tenantId'])
            site['tenantId'] = site['uuid']
        # Original Excel generator appended Z to Vietnam wall-clock values.
        self.asof = dt.datetime.fromisoformat(self.data['asof'].replace('Z', '+00:00')).replace(tzinfo=VN)
        self.reference = dt.datetime.fromisoformat(reference.replace('Z', '+00:00')) if reference else self.asof
        require(self.reference.tzinfo is not None, 'ReferenceTime must contain a timezone offset')
        # Rebase reviewed history by Vietnam calendar dates, preserving its
        # day/night tariff bands. Exact reference instants belong to live cases.
        self.history_shift_days = (self.reference.astimezone(VN).date() - self.asof.date()).days
        self.shift = dt.timedelta(days=self.history_shift_days)
        self.include_live = include_live
        self.index = {}
        for group in ('sites', 'accounts', 'vehicles', 'units', 'slots', 'tariffs', 'policies',
                      'subscriptions', 'bookings', 'sessions', 'payments', 'refunds', 'ops', 'notifications'):
            records = self.data[group]
            self.index[group] = {row['key']: row for row in records}
            require(len(self.index[group]) == len(records), f'Duplicate key in {group}')
        self.index['plans'] = {row['revKey']: row for row in self.data['plans']}
        self.rows = {phase: {} for phase, _ in PHASES}
        self.keys = {}  # Business key -> actual owning row ID (audit references).
        self.live = self.live_cases() if include_live else []
        self.deltas = []
        self.schema = schemas()
        self.validate_graph()

    def time(self, value, minutes=0):
        if value is None:
            return None
        wall = dt.datetime.fromisoformat(value.replace('Z', '+00:00')).replace(tzinfo=VN)
        return utc(wall + self.shift + dt.timedelta(minutes=minutes))

    def relative(self, minutes=0):
        return utc(self.reference + dt.timedelta(minutes=minutes))

    def subscription_end(self, sub):
        start = dt.datetime.fromisoformat(self.time(sub['start']).replace('Z', '+00:00')).astimezone(VN)
        month = start.month % 12 + 1
        year = start.year + (start.month == 12)
        return utc(start.replace(year=year, month=month, day=min(start.day, calendar.monthrange(year, month)[1])))

    def get(self, group, key):
        require(key in self.index[group], f'Missing {group} reference: {key}')
        return self.index[group][key]

    def uid(self, account):
        return self.get('accounts', account)['user']

    def aid(self, account):
        return self.get('accounts', account)['account']

    def scope(self, site):
        s = self.get('sites', site)
        return dict(tenant_id=s['tenantId'], site_id=s['uuid'])

    def add(self, phase, table, key, row, pk='id'):
        require(re.fullmatch('[a-z_]+', table) is not None, 'Invalid table identifier')
        row.setdefault(pk, ident(table + '/' + key))
        self.keys[key] = row[pk]
        table_rows = self.rows[phase].setdefault(table, {'pk': pk, 'rows': []})
        require(table_rows['pk'] == pk, 'Inconsistent primary key')
        table_rows['rows'].append(row)
        return row[pk]

    def live_cases(self):
        vehicles = self.data['vehicles']
        chosen = [self.get('vehicles', k) for k in ('VEH-01-1', 'VEH-02-3', 'VEH-03-1')]
        result = []
        for index, site in enumerate(self.data['sites']):
            bays = [s for s in self.data['slots'] if s['site'] == site['key'] and s['kind'] == 'STANDARD' and not s['backup']]
            if index == 0:
                candidates = [(chosen[0], -90), (chosen[1], -60), (chosen[2], -45)]
            else:
                vehicle = next(v for v in vehicles if v not in chosen and v['key'] != 'VEH-07-2')
                chosen.append(vehicle)
                candidates = [(vehicle, -30)]
            for n, (vehicle, minutes) in enumerate(candidates):
                key = f"LIVE-{site['code']}-{n+1:02}"
                result.append(dict(key=key, uuid=ident(key), site=site['key'], vehicle=vehicle['key'],
                                   driver=vehicle['driver'], slot=bays[n]['key'], entry=self.relative(minutes)))
        return result

    def validate_graph(self):
        require(len(self.data['sites']) == 10, 'Expected ten sites')
        require(collections.Counter(a['role'] for a in self.data['accounts']) ==
                {'BUSINESS_OWNER':10, 'SITE_OPERATOR':10, 'DRIVER':7, 'ADMIN':1}, 'Account role coverage mismatch')
        identity_ids = [a[k] for a in self.data['accounts'] for k in ('user', 'account')]
        require(len(set(identity_ids)) == 56 and all(str(uuid.UUID(v)) == v for v in identity_ids), 'Duplicate/invalid identity IDs')
        plates = [v['norm'] for v in self.data['vehicles']]
        require(len(plates) == len(set(plates)) == 21 and all(re.sub('[^A-Z0-9]', '', v['plate'].upper()) == v['norm']
                for v in self.data['vehicles']), 'Duplicate/invalid registered plates')
        require(collections.Counter(s['type'] for s in self.data['sites']) == {'basement': 5, 'outdoor': 5}, 'Only the two approved models are allowed')
        uuids = set()
        for group in ('sites', 'accounts', 'vehicles', 'units', 'slots', 'tariffs', 'subscriptions',
                      'bookings', 'sessions', 'payments', 'refunds', 'ops', 'notifications'):
            for row in self.data[group]:
                value = row.get('uuid')
                if value:
                    require(str(uuid.UUID(value)) == value and value not in uuids, f'Duplicate/invalid UUID: {group}/{row["key"]}')
                    uuids.add(value)
                if row.get('site'):
                    self.get('sites', row['site'])
                if row.get('vehicle'):
                    v = self.get('vehicles', row['vehicle'])
                    require(v['driver'] == row['driver'], f'Vehicle ownership mismatch: {row["key"]}')
                for foreign_group, foreign_key in (('slots', 'slot'), ('sessions', 'session'),
                                                   ('bookings', 'reservation'), ('payments', 'payment')):
                    if row.get(foreign_key):
                        other = self.get(foreign_group, row[foreign_key])
                        require(other['site'] == row['site'], f'Cross-site {foreign_key}: {row["key"]}')
        for site in self.data['sites']:
            bays = [s for s in self.data['slots'] if s['site'] == site['key']]
            require(len(bays) == 48 and sum(s['backup'] for s in bays) == 3, 'Model capacity/backup mismatch')
            owner = self.get('accounts', site['owner'])
            operator = self.get('accounts', site['operator'])
            require(owner['role'] == 'BUSINESS_OWNER' and operator['role'] == 'SITE_OPERATOR', 'Invalid managing roles')
            require(owner['tenant'] == operator['tenant'] == site['tenant'] and operator['site'] == site['key'], 'Owner/operator scope mismatch')
            for group, expected in (('bookings', 60), ('sessions', 60), ('payments', 130), ('subscriptions', 14)):
                require(sum(r['site'] == site['key'] for r in self.data[group]) == expected, f'{site["key"]}: {group} count mismatch')
            categories = collections.Counter(r['kind'] for r in self.data['ops'] if r['site'] == site['key'])
            require(len(categories) == 10 and all(n == 10 for n in categories.values()), 'Operational history coverage mismatch')
        for unit in self.data['units']:
            if unit['parent']:
                parent = self.get('units', unit['parent'])
                require(parent['site'] == unit['site'] and parent['type'] == 'FLOOR' and unit['type'] == 'ZONE', 'Invalid unit hierarchy')
        for bay in self.data['slots']:
            unit = self.get('units', bay['unit'])
            require(unit['site'] == bay['site'] and unit['node'] == bay['floor'] and unit['type'] == 'ZONE', 'Slot/unit binding mismatch')
        for booking in self.data['bookings']:
            for field in ('policy', 'global'):
                policy = self.get('policies', booking[field])
                require(policy['site'] == (booking['site'] if field == 'policy' else None) and policy['from'] <= booking['created'] and
                        (policy['to'] is None or booking['created'] < policy['to']), 'Wrong effective reservation policy')
        for sub in self.data['subscriptions']:
            plan = self.get('plans', sub['plan'])
            pay = self.get('payments', sub['payment'])
            require(plan['site'] == sub['site'] and plan['price'] == sub['price'] == pay['base'] and sub['start'] < sub['end'], 'Pass plan/price/period mismatch')
            require(plan['from'] <= pay['at'] and (plan['to'] is None or pay['at'] < plan['to']), 'Wrong effective pass revision')
        for payment in self.data['payments']:
            group = {'RESERVATION_FEE':'bookings', 'PARKING_FEE':'sessions', 'MONTHLY_PASS_FEE':'subscriptions'}[payment['kind']]
            target = self.get(group, payment['ref'])
            require(target['payment'] == payment['key'] and target['driver'] == payment['driver'] and target['vehicle'] == payment['vehicle'] and
                    target['site'] == payment['site'], 'Payment ownership/reference mismatch')
        for refund in self.data['refunds']:
            payment = self.get('payments', refund['payment'])
            require(refund['driver'] == payment['driver'] and payment['paidAt'] < refund['at'], 'Refund owner/timeline mismatch')
        for case in self.data['ops']:
            for person in (case['actor'], case['resolver']):
                actor = self.get('accounts', person)
                if actor['role'] != 'DRIVER':
                    require(actor['site'] == case['site'], 'Operational actor outside assigned site')
        for group in ('tariffs', 'policies', 'plans'):
            scopes = collections.defaultdict(list)
            for row in self.data[group]:
                scopes[row['site']].append(row)
            for revisions in scopes.values():
                revisions.sort(key=lambda r: r['r'])
                require([r['r'] for r in revisions] == list(range(1, 11)), 'Non-contiguous revisions')
                require(all(a['to'] == b['from'] for a, b in zip(revisions, revisions[1:])), 'Temporal policy gap/overlap')
                require(revisions[-1]['to'] is None, 'Last revision must remain effective')
        for group in ('bookings', 'sessions'):
            for row in self.data[group]:
                start, end = (row['start'], row['end']) if group == 'bookings' else (row['entry'], row['exit'])
                require(start < end and self.time(end) <= self.relative(), f'Invalid historical period: {row["key"]}')
                tariff = self.get('tariffs', row['tariff'])
                point = row['created'] if group == 'bookings' else row['exit']
                require(tariff['site'] == row['site'] and tariff['from'] <= point and (tariff['to'] is None or point < tariff['to']), 'Wrong effective tariff')
        visits = collections.defaultdict(list)
        slots = collections.defaultdict(list)
        for row in self.data['sessions']:
            visits[row['vehicle']].append((self.time(row['entry']), self.time(row['exit']), row['key']))
            slots[row['slot']].append((self.time(row['entry']), self.time(row['exit']), row['key']))
            if row['coverage']:
                sub = self.get('subscriptions', row['coverage'])
                require(sub['site'] == row['site'] and sub['vehicle'] == row['vehicle'] and sub['start'] <= row['entry'] < row['exit'] <= sub['end'], 'Invalid subscription coverage')
        for row in self.live:
            visits[row['vehicle']].append((row['entry'], self.relative(120), row['key']))
            slots[row['slot']].append((row['entry'], self.relative(120), row['key']))
        for timeline in [*visits.values(), *slots.values()]:
            timeline.sort()
            require(all(a[1] <= b[0] for a, b in zip(timeline, timeline[1:])), 'Overlapping vehicle/slot session intervals')
        for payment in self.data['payments']:
            require(payment['due'] == payment['base'] + payment['fine'] - payment['credit'] >= 0, 'Invalid proposed payment arithmetic')
            total = sum(r['amount'] for r in self.data['refunds'] if r['payment'] == payment['key'])
            require(total <= payment['due'] and (not total or payment['tx']), 'Refund exceeds collected payment')
        require(not self.data['errors'], 'Workbook input contains unresolved graph errors')

    def pricing_probes(self):
        result = []
        for group in ('bookings', 'sessions'):
            for row in self.data[group]:
                tariff = self.get('tariffs', row['tariff'])
                site = self.get('sites', row['site'])
                start = self.time(row['start'] if group == 'bookings' else row['entry'])
                end = self.time(row['end'] if group == 'bookings' else row['exit'], -2 if group == 'sessions' and row['payment'] else 0)
                result.append(dict(key=row['key'], tenantId=site['tenantId'], siteId=site['uuid'],
                                   tariffId=ident('tariff/' + site['key']), tariffName='CAR ' + site['name'],
                                   revision=tariff['r'], grace=tariff['grace'], day=tariff['day'], night=tariff['night'],
                                   entry=start, exit=end))
        return result

    def compile(self, pricing):
        expected = self.pricing_probes()
        require(set(pricing) == {r['key'] for r in expected}, 'Production pricing probe keys mismatch')
        self.pricing = pricing
        for probe in expected:
            actual = pricing[probe['key']]
            require(actual['AppliedTariffId'] == probe['tariffId'] and actual['AppliedPolicyVersion'] == probe['revision'], 'Wrong pricing assembly result binding')
            require(actual['FinalAmountVnd'] >= 0 and actual['Currency'] == 'VND', 'Invalid production price')
            require(dt.datetime.fromisoformat(actual['LocalEntryTime']) == dt.datetime.fromisoformat(probe['entry'].replace('Z', '+00:00')) and
                    dt.datetime.fromisoformat(actual['LocalExitTime']) == dt.datetime.fromisoformat(probe['exit'].replace('Z', '+00:00')),
                    'Production price timestamps differ from the UTC probes')
        self.identity()
        self.facility()
        self.commercial()
        self.histories()
        self.operations()
        self.notifications()
        self.validate_rows()
        return self.rows

    # Service compilers below never execute their output.
    def identity(self):
        created = self.time('2026-08-01T08:00:00Z')
        approved = self.time('2026-08-02T00:00:00Z')
        for s in self.data['sites']:
            tenant = dict(id=s['tenantId'], code='CD-' + s['code'], name='Đơn vị vận hành ' + s['name'],
                          contact_email=self.get('accounts', s['owner'])['email'], contact_phone=f"000000{s['i']+1:04}",
                          tax_code=None, status='ACTIVE', created_at=created, updated_at=created, deleted_at=None)
            for phase in ('01-user', '02-facility'):
                self.add(phase, 'tenants', s['tenant'], dict(tenant))
        for a in self.data['accounts']:
            self.add('01-user', 'users', a['key'] + '/user', dict(
                id=a['user'], email=a['email'], phone=None, password_hash=PASSWORD + a['user'], full_name=a['name'],
                status='ACTIVE', email_verified_at=created, phone_verified_at=None,
                failed_login_attempts=0, locked_until=None, access_version=0,
                admin_locked_at=None, admin_locked_reason=None, admin_disabled_at=None, admin_disabled_reason=None,
                deleted_at=None, created_at=created, updated_at=created))
            site = self.get('sites', a['site']) if a.get('site') else None
            self.add('01-user', 'accounts', a['key'], dict(id=a['account'], user_id=a['user'], role_code=a['role'],
                tenant_id=site['tenantId'] if site and a['role'] in ('BUSINESS_OWNER', 'SITE_OPERATOR') else None,
                site_id=site['uuid'] if site and a['role'] == 'SITE_OPERATOR' else None, status='ACTIVE', deleted_at=None,
                admin_disabled_at=None, admin_disabled_reason=None, created_at=created, updated_at=created))
        for s in self.data['sites']:
            self.add('01-user', 'owner_applications', 'APP-' + s['code'], dict(
                id=s['uuid'], user_id=self.uid(s['owner']), business_name='Đơn vị vận hành ' + s['name'],
                lot_type=s['type'], terms_id=None, agreed_at=created, tenant_id=s['tenantId'], site_id=s['uuid'],
                approval_requested_by=self.uid(s['owner']), status='approved', submitted_at=created,
                lot_setup=dict(name=s['name'], address=s['address'], latitude=s['lat'], longitude=s['lng'],
                    lotType=s['type'], vehicleCategories=['CAR'], totalSlots=48, floors=2 if s['type'] == 'basement' else 1,
                    devices=[], modelFileName=('underground' if s['type'] == 'basement' else 'outdoor') + '_parking_lot.glb',
                    hourlyRate=s['day'], dailyRate=0, nightRate=s['night'], gracePeriodMinutes=s['grace'],
                    subscriptionMonthly=s['monthly'], subscriptionYearly=0, policyAccepted=True),
                reviewed_at=approved, reviewed_by=self.uid('ADM-01'), review_note='CUSTOMER-DEMO-V1: approved local fixture, no external registration'))
            self.add('01-user', 'operator_grants', 'GRANT-' + s['code'], dict(
                account_id=self.aid(s['operator']), created_by=self.uid(s['owner']), created_at=approved), 'account_id')
        for v in self.data['vehicles']:
            self.add('01-user', 'vehicles', v['key'], dict(id=v['uuid'], account_id=self.aid(v['driver']),
                original_plate=v['plate'], normalized_plate=v['norm'], vehicle_type='CAR', binding_revision=1,
                deleted_at=None, created_at=created, updated_at=created))

    def facility(self):
        created = self.time('2026-08-02T00:00:00Z')
        occupied = {r['slot']: r for r in self.live}
        for s in self.data['sites']:
            model = ('underground' if s['type'] == 'basement' else 'outdoor') + '_parking_lot.glb'
            self.add('02-facility', 'parking_sites', s['key'], dict(id=s['uuid'], **self.scope(s['key']),
                site_code=s['code'], name=s['name'], address=s['address'], latitude=s['lat'], longitude=s['lng'],
                total_physical_capacity=48, status='ACTIVE', lot_type=s['type'], model_file_name=model,
                max_floors=2 if s['type'] == 'basement' else 1, deleted_at=None, created_at=created, updated_at=created))
            # site_id is the PK, not an additional parking_sites column.
            self.rows['02-facility']['parking_sites']['rows'][-1].pop('site_id')
            self.add('02-facility', 'structure_backup_policies', 'BACKUP-' + s['code'], dict(
                **self.scope(s['key']), unit_id=None, vehicle_type='CAR', count=3, created_at=created, updated_at=created))
            self.add('02-facility', 'owner_onboarding_provisions', 'PROVISION-' + s['code'], dict(
                application_id=s['uuid'], site_id=s['uuid'], payload=dict(fixture='CUSTOMER-DEMO-V1',
                    siteId=s['uuid'], tenantId=s['tenantId'], lotType=s['type'], modelFileName=model,
                    referenceLocation=True), created_at=created), 'application_id')
            self.add('06-publication', 'facility_discovery_publications', 'PUBLICATION-' + s['code'], dict(
                site_id=s['uuid'], tenant_id=s['tenantId'], configuration_version=ident('publication/' + s['key']),
                lot_type=s['type'], categories=['CAR'], window_start=None, window_end=None, window_state=None,
                published_at=created), 'site_id')
        for u in self.data['units']:
            site = self.get('sites', u['site'])
            parent = self.get('units', u['parent']) if u['parent'] else None
            path = f"/{site['uuid']}/" + (parent['uuid'] + '/' if parent else '') + u['uuid'] + '/'
            self.add('02-facility', 'spatial_units', u['key'], dict(id=u['uuid'], **self.scope(u['site']),
                parent_id=parent['uuid'] if parent else None, path=path, unit_type=u['type'],
                name=u['node'] if u['type'] == 'FLOOR' else 'Zone ' + u['node'], max_capacity=u['capacity'],
                created_at=created, updated_at=created, deleted_at=None))
            self.add('02-facility', 'spatial_unit_capacities', 'CAP-' + u['key'], dict(
                **self.scope(u['site']), spatial_unit_id=u['uuid'], vehicle_type='CAR', max_capacity=u['capacity'],
                created_at=created, updated_at=created))
        for s in self.data['slots']:
            self.add('02-facility', 'parking_slots', s['key'], dict(id=s['uuid'], **self.scope(s['site']),
                spatial_unit_id=self.get('units', s['unit'])['uuid'], slot_code=s['node'], slot_type=s['kind'],
                supported_vehicle_type='CAR', features=None, coordinates_3d=None,
                physical_state='OCCUPIED' if s['key'] in occupied else 'AVAILABLE',
                reservation_state='BACKUP' if s['backup'] else None, deleted_at=None,
                created_at=created, updated_at=occupied[s['key']]['entry'] if s['key'] in occupied else created))
            self.add('02-facility', 'slot_compatibilities', 'COMPAT-' + s['key'], dict(
                **self.scope(s['site']), slot_id=s['uuid'], vehicle_type='CAR', created_at=created))

    @staticmethod
    def tariff_rules(t):
        return dict(timeZoneId='Asia/Ho_Chi_Minh', roundingMode='HALF_UP_THOUSAND',
                    freeParkingGraceMinutes=t['grace'], timeBlocks=[
                        dict(blockCode='DAY', startTime='06:00', endTime='22:00', ratePerHourVnd=t['day']),
                        dict(blockCode='NIGHT', startTime='22:00', endTime='06:00', ratePerHourVnd=t['night'])])

    @staticmethod
    def policy_values(late):
        return dict(RESERVATION_MIN_DURATION=15, RESERVATION_MAX_DURATION=1440,
            MAX_ADVANCE_BOOKING=10080, INTER_BOOKING_BUFFER=0, PAYMENT_HOLD_DURATION=5,
            RESERVATION_PROTECTION_WINDOW=240, ALLOCATION_LEAD_TIME=60, FACILITY_FAILURE_REFUND_LEAD_TIME=15,
            OCCUPANCY_VALIDITY_TIMESPAN=240, ARRIVAL_LATE_TOLERANCE=late, RAPID_CANCELLATION_COUNT=2,
            RAPID_CANCELLATION_WINDOW=15, RAPID_CANCELLATION_RESTRICTION_DURATION=180, DAILY_CANCELLATION_LIMIT=5)

    def policy_snapshot(self, booking):
        site = self.get('policies', booking['policy'])
        glob = self.get('policies', booking['global'])
        return dict(Platform=dict(Id=ident('operational_policies/' + glob['key']), Version=glob['r']),
                    Site=dict(Id=ident('operational_policies/' + site['key']), Version=site['r']),
                    Values=self.policy_values(site['late']), ArrivalLateToleranceEnabled=True,
                    CancellationTimezone='Asia/Ho_Chi_Minh')

    def commercial(self):
        for s in self.data['sites']:
            created = self.time(self.get('tariffs', 'TAR-' + s['code'] + '-01')['from'])
            current = next(t for t in self.data['tariffs'] if t['site'] == s['key'] and t['r'] == 10)
            self.add('03-payment', 'tariffs', 'TARIFF-' + s['code'], dict(id=ident('tariff/' + s['key']),
                **self.scope(s['key']), name='CAR ' + s['name'], vehicle_type='CAR',
                free_parking_grace_minutes=current['grace'], tariff_rules=self.tariff_rules(current),
                is_active=True, deleted_at=None, created_at=created, updated_at=self.time(current['from'])))
            plan = next(p for p in self.data['plans'] if p['site'] == s['key'] and p['r'] == 10)
            self.add('04-operations', 'parking_pass_plans', plan['key'], dict(id=plan['uuid'], **self.scope(s['key']),
                product_type='MONTHLY', entitlement_type='WHEN_SPACE_AVAILABLE', is_enabled=True, status='PUBLISHED',
                active_revision=10, draft_revision=None, draft_payload=None, created_by=self.uid(s['owner']),
                updated_by=self.uid(s['owner']), created_at=created, updated_at=self.time(plan['from'])))
            self.add('03-payment', 'subscription_financial_terms', 'FIN-' + s['code'], dict(
                id=plan['termId'], **self.scope(s['key']), plan_id=plan['uuid'], product_type='MONTHLY', active_revision=10,
                currency='VND', is_active=True, created_by=self.uid(s['owner']), created_at=created, updated_at=self.time(plan['from'])))
            self.add('04-operations', 'reservation_quota_configs', 'QUOTA-' + s['code'], dict(
                **self.scope(s['key']), vehicle_type='CAR', max_reservation_quota=12, is_active=True,
                created_at=created, updated_at=created))
            self.add('04-operations', 'structure_site_state', 'STATE-' + s['code'],
                     dict(site_id=s['uuid'], tenant_id=s['tenantId'], active=True), 'site_id')
        for t in self.data['tariffs']:
            s = self.get('sites', t['site'])
            self.add('03-payment', 'policy_revisions', t['key'], dict(id=t['uuid'],
                policy_id=ident('tariff/' + s['key']), policy_type='TARIFF', revision_number=t['r'],
                effective_from=self.time(t['from']), effective_to=self.time(t['to']), scope_type='SITE',
                scope_id=s['uuid'], policy_values=self.tariff_rules(t), created_by=self.uid(s['owner']), created_at=self.time(t['from'])))
        for p in self.data['plans']:
            s = self.get('sites', p['site'])
            self.add('04-operations', 'parking_pass_plan_revisions', p['revKey'], dict(
                id=p['revId'], plan_id=p['uuid'], **self.scope(p['site']), revision_number=p['r'], product_type='MONTHLY',
                zone_id=None, vehicle_types=['CAR'], ordinary_coverage_rules=dict(dayCovered=True, nightCovered=True, excludedZoneIds=[]),
                contract_timezone='Asia/Ho_Chi_Minh', effective_from=self.time(p['from']), effective_to=self.time(p['to']),
                publish_note='CUSTOMER-DEMO-V1: monthly access when space is available', published_by=self.uid(s['owner']), created_at=self.time(p['from'])))
            self.add('03-payment', 'subscription_financial_term_revisions', 'FIN-' + p['revKey'], dict(
                id=p['termRevId'], financial_term_id=p['termId'], plan_id=p['uuid'], plan_revision=p['r'], revision_number=p['r'],
                vehicle_prices=[dict(vehicleType='CAR', fullPeriodPrice=p['price'])],
                refund_policy=dict(voluntaryBeforeStartPercent=100, voluntaryInPeriodPercent=50, facilityClosurePercent=100, roundingMode='HALF_UP_THOUSAND'),
                effective_from=self.time(p['from']), effective_to=self.time(p['to']), created_by=self.uid(s['owner']), created_at=self.time(p['from'])))
        for p in self.data['policies']:
            scope = self.scope(p['site']) if p['site'] else dict(tenant_id=None, site_id=None)
            row = dict(**scope, version=p['r'], effective_from=self.time(p['from']), effective_until=self.time(p['to']),
                arrival_late_tolerance_minutes=p['late'], arrival_late_tolerance_enabled=True if p['site'] else None,
                published_by=self.uid(p['actor']), publish_note='CUSTOMER-DEMO-V1 policy revision',
                is_active=True, created_at=self.time(p['from']), updated_at=self.time(p['from']))
            if not p['site']:
                row.update(payment_hold_duration_minutes=5, min_reservation_duration_minutes=15, max_reservation_duration_hours=24,
                    max_advance_booking_days=7, inter_booking_buffer_minutes=0, reservation_protection_window_hours=4,
                    allocation_lead_time_minutes=60, facility_failure_refund_lead_minutes=15, occupancy_validity_timespan_hours=4,
                    rapid_cancellation_count=2, rapid_cancellation_window_minutes=15, rapid_cancellation_restriction_minutes=180,
                    daily_cancellation_limit=5, cancellation_timezone='Asia/Ho_Chi_Minh',
                    override_bounds=dict(ARRIVAL_LATE_TOLERANCE=dict(minimum=15, maximum=30)))
            self.add('04-operations', 'operational_policies', p['key'], row)

    def histories(self):
        # Closed history uses the supported terms branch. No fabricated provider proof,
        # broker message, signing token or unfinished Saga is inserted.
        for b in self.data['bookings']:
            v = self.get('vehicles', b['vehicle'])
            payment = self.get('payments', b['payment'])
            price = self.pricing[b['key']]['FinalAmountVnd']
            require(price == b['amount'], 'Reservation price differs from approved quote; revise manifest')
            confirmed = self.time(payment['paidAt']) if payment['tx'] else None
            pricing = dict(bookedAmount=price, depositAmount=price, currency='VND',
                tariffId=ident('tariff/' + b['site']), tariffRevisionId=self.get('tariffs', b['tariff'])['uuid'],
                pricingCalculation=self.pricing[b['key']], fixture='CUSTOMER-DEMO-V1')
            self.add('04-operations', 'reservation_requests', 'REQUEST-' + b['key'], dict(
                id=b['request'], user_id=self.uid(b['driver']), account_id=self.aid(b['driver']), idempotency_key=b['request'],
                operation='CREATE_RESERVATION', intent_json=dict(siteId=self.scope(b['site'])['site_id'], vehicleId=v['uuid'],
                    slotId=self.get('slots', b['slot'])['uuid'], startTime=self.time(b['start']), endTime=self.time(b['end']), fixture='CUSTOMER-DEMO-V1'),
                fingerprint=digest(dict(booking=b['key'], reference=utc(self.reference))), state='HOLD_CREATED',
                admitted_at=self.time(b['created']), overall_deadline=self.time(b['created'], 2),
                attempt_id=ident('attempt/' + b['key']), reservation_id=b['uuid'], vehicle_binding_state='ACTIVE',
                vehicle_binding_revision=1, vehicle_binding_checked_at=self.time(b['created']), vehicle_plate=v['norm'],
                resolved_site_id=self.scope(b['site'])['site_id'], resolved_tenant_id=self.scope(b['site'])['tenant_id']))
            terms = self.add('04-operations', 'reservation_terms', 'TERMS-' + b['key'], dict(
                account_id=self.aid(b['driver']), intent_fingerprint=digest(dict(booking=b['key'], reference=utc(self.reference))),
                version='customer-demo-v1', valid_until=self.time(b['created'], 5), snapshot_json=pricing, accepted_request_id=b['request']))
            cancellation = self.time(b['created'], 60) if b['status'] == 'CANCELLED' else None
            self.add('04-operations', 'reservations', b['key'], dict(id=b['uuid'], request_id=b['request'], vehicle_id=v['uuid'],
                terms_id=terms, terms_version='customer-demo-v1', quote_id=None, selected_payment_method='PAYOS',
                booked_amount=price, deposit_amount=price, currency='VND', payment_order_id=payment['uuid'],
                confirmation_state='CONFIRMED' if confirmed else 'NO_ENTITLEMENT',
                confirmation_effect_id=ident('confirmation/' + b['key']) if confirmed else None,
                confirmation_evaluated_at=confirmed, confirmed_at=confirmed, collection_id=payment['tx'],
                **self.scope(b['site']), account_id=self.aid(b['driver']), target_slot_id=self.get('slots', b['slot'])['uuid'],
                active_claim_slot_id=None, original_plate=v['plate'], normalized_plate=v['norm'], vehicle_type='CAR',
                expected_start_time=self.time(b['start']), expected_end_time=self.time(b['end']), status=b['status'],
                hold_expires_at=self.time(b['created'], 5), cancelled_at=cancellation,
                accepted_pricing_snapshot=pricing, accepted_operational_policy_snapshot=self.policy_snapshot(b),
                version=1, created_at=self.time(b['created'])))
            if cancellation:
                self.add('04-operations', 'reservation_cancellation_evidence', 'CANCEL-' + b['key'], dict(
                    reservation_id=b['uuid'], account_id=self.aid(b['driver']), cancelled_at=cancellation,
                    reason='VOLUNTARY', restricted_until=None, policy_snapshot=self.policy_snapshot(b)))
        for sub in self.data['subscriptions']:
            p = self.get('plans', sub['plan'])
            v = self.get('vehicles', sub['vehicle'])
            pay = self.get('payments', sub['payment'])
            plan_snapshot = dict(PlanId=p['uuid'], PlanRevision=p['r'], ProductType='MONTHLY', EntitlementType='WHEN_SPACE_AVAILABLE',
                SiteId=self.scope(sub['site'])['site_id'], ZoneId=None, VehicleType='CAR', TimeZoneId='Asia/Ho_Chi_Minh',
                OrdinaryCoverageRules=dict(dayCovered=True, nightCovered=True, excludedZoneIds=[]), EffectivePolicyParams={})
            financial_snapshot = dict(FinancialTermId=p['termId'], FinancialTermRevision=p['r'], PlanId=p['uuid'], PlanRevision=p['r'],
                ProductType='MONTHLY', VehicleType='CAR', FullPeriodPrice=sub['price'], Currency='VND',
                RefundPolicySnapshot=dict(VoluntaryBeforeStartPercent=100, VoluntaryInPeriodPercent=50, FacilityClosurePercent=100, RoundingMode='HALF_UP_THOUSAND'),
                QuotedAt=self.time(pay['at']))
            self.add('04-operations', 'pass_subscription_requests', 'REQUEST-' + sub['key'], dict(
                id=sub['request'], user_id=self.uid(sub['driver']), account_id=self.aid(sub['driver']),
                idempotency_key=sub['request'], fingerprint=digest(plan_snapshot), **self.scope(sub['site']),
                vehicle_id=v['uuid'], license_plate=v['norm'], vehicle_type='CAR', plan_id=p['uuid'], plan_revision=p['r'],
                financial_term_id=p['termId'], financial_term_revision=p['r'], amount=sub['price'], demo_purchase=False,
                currency='VND', payment_hold_minutes=5, plan_snapshot_json=plan_snapshot, financial_snapshot_json=financial_snapshot,
                state='ACTIVE', code=None, admitted_at=self.time(pay['at']), overall_deadline=self.time(pay['at'], 2),
                attempt_id=ident('attempt/' + sub['key']), attempt_number=1, attempt_deadline=self.time(pay['at'], 2),
                next_action_at=self.time(pay['paidAt']), decision_id=ident('decision/' + sub['key']), decided_at=self.time(pay['at']),
                awaiting_reply=False, payment_order_id=pay['uuid'], payment_order_expires_at=self.time(pay['at'], 5),
                payment_event_id=ident('payment-event/' + sub['key']), payment_transaction_id=pay['tx'],
                active_at=self.time(sub['start']), expire_at=self.subscription_end(sub)))
            self.add('04-operations', 'subscribed_vehicles', sub['key'], dict(subscription_id=sub['uuid'], **self.scope(sub['site']),
                license_plate=v['norm'], vehicle_type='CAR', transaction_id=pay['tx'], active_at=self.time(sub['start']), expire_at=self.subscription_end(sub)), 'subscription_id')
            # Runtime ListOwnPassSubscriptions joins entitlement.SubscriptionId to request.Id.
            self.rows['04-operations']['subscribed_vehicles']['rows'][-1]['subscription_id'] = sub['request']
            self.keys[sub['key']] = sub['request']
        for session in [*self.data['sessions'], *self.live]:
            live = session in self.live
            v = self.get('vehicles', session['vehicle'])
            slot = self.get('slots', session['slot'])
            pay = self.get('payments', session['payment']) if not live and session['payment'] else None
            entry = session['entry'] if live else self.time(session['entry'])
            self.add('04-operations', 'parking_sessions', session['key'], dict(id=session['uuid'], **self.scope(session['site']),
                reservation_id=self.get('bookings', session['reservation'])['uuid'] if not live and session['reservation'] else None,
                account_id=self.aid(session['driver']) if not live and session['reservation'] else None,
                current_slot_id=slot['uuid'], current_spatial_unit_id=self.get('units', slot['unit'])['uuid'],
                original_plate=v['plate'], normalized_plate=v['norm'], vehicle_type='CAR', ticket_reference='CD-' + session['key'],
                entry_time=entry, exit_time=None if live else self.time(session['exit']),
                location_scanned_at=self.time(session['entry'], 10) if not live and any(o['kind'] == 'OVERRIDE' and o['session'] == session['key'] for o in self.data['ops']) else entry,
                checkout_payment_order_id=pay['uuid'] if pay else None, checkout_paid_at=self.time(pay['paidAt']) if pay else None,
                session_status='ACTIVE' if live else 'COMPLETED', version=1, created_at=entry))
            override = next((o for o in self.data['ops'] if o['kind'] == 'OVERRIDE' and o['session'] == session['key']), None) if not live else None
            if override:
                previous = self.recovery_slot(session['site'])
                self.add('04-operations', 'slot_allocations', 'PRIOR-ALLOC-' + session['key'], dict(
                    **self.scope(session['site']), reservation_id=self.get('bookings', session['reservation'])['uuid'] if session['reservation'] else None,
                    parking_session_id=session['uuid'], slot_id=previous['uuid'], allocated_start_time=entry,
                    allocated_end_time=self.time(session['entry'], 10), allocation_status='RELEASED', created_at=entry))
            self.add('04-operations', 'slot_allocations', 'ALLOC-' + session['key'], dict(
                id=ident('allocation/' + session['key']) if live else session['allocation'], **self.scope(session['site']),
                reservation_id=self.get('bookings', session['reservation'])['uuid'] if not live and session['reservation'] else None,
                parking_session_id=session['uuid'], slot_id=slot['uuid'], allocated_start_time=self.time(session['entry'], 10) if override else entry,
                allocated_end_time=self.relative(240) if live else self.time(session['exit']), allocation_status='OCCUPIED' if live else 'RELEASED',
                created_at=self.time(session['entry'], 10) if override else entry))
            if not live:
                fines = []
                if session['fine']:
                    case = next(o for o in self.data['ops'] if o['kind'] == 'FINE' and o['session'] == session['key'])
                    fine = self.add('04-operations', 'session_fines', case['key'], dict(id=case['uuid'],
                        **self.scope(session['site']), session_id=session['uuid'], account_id=self.aid(session['driver']), fine_code='PUBLISHED_PARKING_OBLIGATION',
                        reason='CUSTOMER-DEMO-V1 historical published obligation', original_amount=session['fine'], adjusted_amount=session['fine'], status='PAID',
                        issued_by=self.uid(self.get('sites', session['site'])['operator']), issued_at=self.time(case['at']),
                        created_at=self.time(case['at']), updated_at=self.time(session['exit'], -1), version=1))
                    fines = [dict(fineId=fine, fineCode='PUBLISHED_PARKING_OBLIGATION', reason='CUSTOMER-DEMO-V1 historical published obligation',
                                  originalAmount=session['fine'], adjustedAmount=session['fine'])]
                self.add('04-operations', 'session_checkout_preparations', 'CHECKOUT-' + session['key'], dict(
                    **self.scope(session['site']), session_id=session['uuid'], cutoff_at=self.time(session['exit'], -2 if pay else 0),
                    base_fee_covered=bool(session['coverage']), frozen_fine_total=session['fine'], frozen_fine_snapshot=fines,
                    payment_order_id=pay['uuid'] if pay else None, created_at=self.time(session['exit'], -2 if pay else 0), updated_at=self.time(session['exit'], -2 if pay else 0)))
        self.payment_history()

    def payment_history(self):
        for number, p in enumerate(self.data['payments'], 1):
            v = self.get('vehicles', p['vehicle'])
            site = self.get('sites', p['site'])
            group = {'RESERVATION_FEE': 'bookings', 'PARKING_FEE': 'sessions', 'MONTHLY_PASS_FEE': 'subscriptions'}[p['kind']]
            ref_type = {'RESERVATION_FEE': 'RESERVATION', 'PARKING_FEE': 'PARKING_SESSION', 'MONTHLY_PASS_FEE': 'MONTHLY_PASS'}[p['kind']]
            target = self.get(group, p['ref'])
            # The public pass ID is the subscription request ID, not its entitlement ID.
            ref_id = target['request'] if group == 'subscriptions' else target['uuid']
            calc = self.pricing.get(p['ref'])
            base = calc['FinalAmountVnd'] if calc and p['kind'] == 'PARKING_FEE' else p['base']
            final = base + p['fine'] - p['credit']
            require(final >= 0, 'Deposit exceeds charge')
            if final != p['due']:
                self.deltas.append(dict(payment=p['key'], workbook=p['due'], compiled=final, reason='Production checkout cutoff is two minutes before exit'))
            order_code = str(8261203000000 + number)
            expires = self.time(target['created'], 5) if group == 'bookings' else self.time(p['at'], 5)
            updated = self.time(p['paidAt'] or p['at'])
            if p['status'] == 'CANCELLED':
                updated = expires
            if p['status'] == 'REFUNDED':
                updated = max(self.refund_time(r) for r in self.data['refunds'] if r['payment'] == p['key'])
            self.add('03-payment', 'payment_orders', p['key'], dict(id=p['uuid'], **self.scope(p['site']),
                account_id=self.aid(p['driver']), order_code=order_code, idempotency_key='CUSTOMER-DEMO-V1/' + p['key'],
                order_type=p['kind'], reference_type=ref_type, reference_id=ref_id, quote_id=None,
                reviewed_method=None, reviewed_currency=None, terms_version='customer-demo-v1' if group == 'bookings' else None,
                is_provisioning_fence=False, zero_disposition_reason=None, plate_number=v['plate'], amount=base + p['fine'],
                discount_amount=0, deposit_deducted=p['credit'], final_amount=final, status=p['status'],
                expires_at=expires, created_at=self.time(p['at']), updated_at=updated))
            if p['tx']:
                self.add('03-payment', 'payment_transactions', 'TX-' + p['key'], dict(id=p['tx'], tenant_id=site['tenantId'],
                    payment_order_id=p['uuid'], transaction_type='PAYMENT', payment_method=p['method'],
                    gateway_transaction_id=None, provider_collection_reference=None, provider_verified_at=None,
                    idempotency_key='CUSTOMER-DEMO-V1/' + p['key'], amount=final, status='SUCCESS',
                    paid_at=self.time(p['paidAt']), created_at=self.time(p['paidAt'])))
                entry = self.time(target['entry']) if group == 'sessions' else self.time(target['start'])
                cutoff = self.time(p['at']) if group == 'sessions' else self.subscription_end(target) if group == 'subscriptions' else self.time(target['end'])
                duration = calc['InvoiceRoundedMinutes'] if calc else 0
                snapshot = dict(OrderCode=order_code, AccountId=self.aid(p['driver']), CustomerType='REGISTERED_DRIVER',
                    DisplayName=self.get('accounts', p['driver'])['name'], SiteName=site['name'], VehicleType='CAR', PlateNumber=v['plate'],
                    EntryTime=entry, PricingCutoffAt=cutoff, TotalDurationMinutes=duration,
                    BillableDurationMinutes=int(calc['BilledMinutes']) if calc else 0,
                    TariffId=calc['AppliedTariffId'] if calc else str(uuid.UUID(int=0)),
                    TariffVersion=calc['AppliedPolicyVersion'] if calc else 0, PolicyName=calc['AppliedTariffName'] if calc else 'MONTHLY',
                    FreeParkingGraceMinutes=calc['FreeParkingGraceMinutes'] if calc else 0,
                    SubtotalParkingFee=base, TotalPenaltyFee=p['fine'], DiscountAmount=0,
                    DepositAmount=p['credit'], DepositDeducted=p['credit'], SurplusRefund=0, FinalTotalAmount=final,
                    Currency='VND', Status='PAID', IsSettled=True, PaidAt=self.time(p['paidAt']), PaymentMethod=p['method'],
                    TransactionReference=p['tx'], GatewayTransactionId=None,
                    LineItems=[dict(ItemType=p['kind'], Description='CUSTOMER-DEMO-V1 historical fixture',
                        StartTime=entry, EndTime=cutoff, DurationMinutes=duration, CoveredMinutes=0,
                        ChargeableMinutes=int(calc['BilledMinutes']) if calc else 0,
                        UnitRate=target.get('rate', base), Unit='HOURLY' if calc else 'PERIOD', Amount=base)])
                if p['fine']:
                    snapshot['LineItems'].append(dict(ItemType='FINE', Description='Published parking obligation', DurationMinutes=0,
                        CoveredMinutes=0, ChargeableMinutes=0, UnitRate=p['fine'], Unit='ONCE', Amount=p['fine']))
                self.add('03-payment', 'invoices', p['invoice'], dict(tenant_id=site['tenantId'], payment_order_id=p['uuid'], site_id=site['uuid'],
                    reference_type=ref_type, reference_id=ref_id, session_id=ref_id if group == 'sessions' else None,
                    invoice_number='CD-' + p['invoice'], total_parked_minutes=duration, base_parking_fee=base,
                    overstay_penalty_fee=p['fine'], final_amount=final, pricing_snapshot=snapshot, created_at=self.time(p['paidAt'])))
        for r in self.data['refunds']:
            p = self.get('payments', r['payment'])
            site = self.get('sites', r['site'])
            tx = self.add('03-payment', 'payment_transactions', 'REFUND-TX-' + r['key'], dict(
                tenant_id=site['tenantId'], payment_order_id=p['uuid'], transaction_type='REFUND', payment_method=p['method'],
                gateway_transaction_id=None, provider_collection_reference=None, provider_verified_at=None,
                idempotency_key='CUSTOMER-DEMO-V1/' + r['key'], amount=r['amount'], status='SUCCESS', paid_at=self.refund_time(r), created_at=self.refund_time(r)))
            is_cancel = r['reason'] == 'VOLUNTARY_EARLY_CANCELLATION'
            target = self.get('bookings', r['target'])['uuid'] if is_cancel else next(
                o['uuid'] for o in self.data['ops'] if o['kind'] == 'APPEAL' and self.get('sessions', o['session'])['payment'] == r['payment'])
            self.add('03-payment', 'refund_requests', r['key'], dict(id=r['uuid'], tenant_id=site['tenantId'], payment_order_id=p['uuid'],
                collection_id=tx, source_collection_id=p['tx'], source_reference_type='RESERVATION' if is_cancel else 'FINANCIAL_APPEAL',
                source_reference_id=target, idempotency_key='CUSTOMER-DEMO-V1/' + r['key'], refund_reason_code=r['reason'],
                amount=r['amount'], reason=r['reason'], status='REFUND_COMPLETED', approved_by=self.uid(site['owner']),
                handled_by_owner=True, created_at=self.refund_time(r), updated_at=self.refund_time(r)))

    def recovery_slot(self, site):
        return [s for s in self.data['slots'] if s['site'] == site and s['kind'] == 'STANDARD' and not s['backup']][-5]

    def operation_times(self, case):
        if case['kind'] == 'SLOT_CHANGE':
            # Model reconfiguration follows the maintenance/emergency release.
            return self.time(case['end'], 5), self.time(case['end'], 10)
        if case['kind'] in ('INCIDENT', 'VIOLATION', 'OVERRIDE') and case['session']:
            session = self.get('sessions', case['session'])
            offsets = {'INCIDENT': (4, 15), 'VIOLATION': (5, 8), 'OVERRIDE': (10, 11)}
            start, end = offsets[case['kind']]
            return self.time(session['entry'], start), self.time(session['entry'], end)
        if case['kind'] == 'FINE':
            pay = self.get('payments', self.get('sessions', case['session'])['payment'])
            return self.time(case['at']), self.time(pay['paidAt'])
        return self.time(case['at']), self.time(case['end'])

    def refund_time(self, refund):
        if refund['reason'] == 'ACCEPTED_FINE_APPEAL':
            case = next(o for o in self.data['ops'] if o['kind'] == 'APPEAL' and
                        self.get('sessions', o['session'])['payment'] == refund['payment'])
            return self.time(case['end'], 1)
        return self.time(refund['at'])

    def operations(self):
        for o in self.data['ops']:
            site = self.get('sites', o['site'])
            slot = self.get('slots', o['slot'])
            session = self.get('sessions', o['session']) if o['session'] else None
            reservation = self.get('bookings', o['reservation']) if o['reservation'] else None
            common = dict(id=o['uuid'], **self.scope(o['site']))
            at, end = self.operation_times(o)
            actor, resolver = self.uid(o['actor']), self.uid(o['resolver'])
            if o['kind'] == 'MAINTENANCE':
                self.add('02-facility', 'structure_maintenance_windows', o['key'], dict(**common,
                    unit_id=self.get('units', slot['unit'])['uuid'], slot_id=slot['uuid'], service_window=f'[{at},{end})', reason=o['reason'],
                    created_by=actor, created_at=at, cancelled_at=None, enforcement_state='acknowledged',
                    enforcement_ref=ident('maintenance-enforcement/' + o['key']), acknowledged_at=at, start_notified_at=at, end_notified_at=end, revision=1))
            elif o['kind'] == 'EMERGENCY':
                self.add('02-facility', 'structure_emergency_restrictions', o['key'], dict(**common,
                    mode='EMERGENCY', scope='SLOT', unit_id=self.get('units', slot['unit'])['uuid'], slot_id=slot['uuid'],
                    affected_slot_ids=[slot['uuid']], reason=o['reason'], effective_from=at, effective_until=end,
                    created_by=actor, created_at=at, released_at=end, released_by=resolver))
            elif o['kind'] in ('SLOT_CHANGE', 'BACKUP_CHANGE'):
                # ConfigureSlot permits slot type, but forbids owner geometry/features edits.
                before = dict(slotId=slot['uuid'], slotType=slot['kind'], physicalState='AVAILABLE') if o['kind'] == 'SLOT_CHANGE' else dict(vehicleType='CAR', count=3)
                after = dict(slotId=slot['uuid'], slotType='VIP', physicalState='AVAILABLE') if o['kind'] == 'SLOT_CHANGE' else dict(vehicleType='CAR', count=4)
                self.add('02-facility', 'structure_operations', o['key'], dict(**common, actor_id=actor, idempotency_key=o['uuid'],
                    request=dict(type=o['kind'], before=before, after=after, fixture='CUSTOMER-DEMO-V1'),
                    status='completed', physical_committed=True, impact=dict(affectedSlotIds=[slot['uuid']]), reason=o['reason'], created_at=at, updated_at=end))
                self.add('02-facility', 'structure_change_audit', 'CHANGE-' + o['key'], dict(site_id=site['uuid'], actor_id=actor,
                    operation_id=o['uuid'], before_state=before, after_state=after, created_at=at))
                self.rows['02-facility']['structure_operations']['rows'][-1]['request']['steps'] = [before, after, dict(before)]
                self.add('02-facility', 'structure_change_audit', 'RESTORE-' + o['key'], dict(site_id=site['uuid'], actor_id=actor,
                    operation_id=o['uuid'], before_state=after, after_state=before, created_at=end))
                self.add('02-facility', 'structure_slot_audit', 'SLOT-AUDIT-' + o['key'], dict(site_id=site['uuid'], slot_id=slot['uuid'],
                    actor_id=actor, action=o['kind'], reason=o['reason'], created_at=end))
            elif o['kind'] == 'INCIDENT':
                self.add('04-operations', 'operational_incidents', o['key'], dict(**common, incident_type='OTHER',
                    reference_id=reservation['uuid'] if reservation else None, slot_id=slot['uuid'],
                    session_id=session['uuid'] if session else None, reservation_id=reservation['uuid'] if reservation else None,
                    description=o['reason'], evidence_available=False, evidence_url=None, observation_time=at, receipt_time=at,
                    is_offline_outage_report=False, reported_by=actor, assigned_to=resolver, status='CLOSED', resolved_at=end,
                    resolution_notes=o['reason'], idempotency_key='CUSTOMER-DEMO-V1/' + o['key'], version=1, created_at=at, updated_at=end))
                for suffix, previous, status, instant in [('opened', None, 'REPORTED', at), ('closed', 'REPORTED', 'CLOSED', end)]:
                    self.add('04-operations', 'operational_incident_history', o['key'] + '/' + suffix, dict(
                        **self.scope(o['site']), incident_id=o['uuid'], from_status=previous, to_status=status, actor_user_id=actor,
                        action='REPORT' if suffix == 'opened' else 'RESOLVE', reason=o['reason'], evidence_available=False, occurred_at=instant))
                self.add('02-facility', 'operator_incident_events', 'EVENT-' + o['key'], dict(**self.scope(o['site']), actor_id=actor,
                    id=o['uuid'], incident_type='OTHER', details=o['reason'], status='resolved', created_at=at))
            elif o['kind'] == 'VIOLATION':
                incident_key = o['key'].replace('VIOLATION-', 'INCIDENT-')
                previous = self.recovery_slot(o['site'])
                prior_allocation = ident('slot_allocations/PRIOR-ALLOC-' + session['key'])
                self.add('04-operations', 'violation_findings', o['key'], dict(**common,
                    incident_id=self.get('ops', incident_key)['uuid'], session_id=session['uuid'] if session else None,
                    reservation_id=reservation['uuid'] if reservation else None, observed_slot_id=previous['uuid'], expected_slot_id=slot['uuid'],
                    actual_allocation_id=prior_allocation, violation_category='WRONG_SLOT_PARKING', status='CONFIRMED',
                    observation_time=at, receipt_time=at, evidence_available=False, notes=o['reason'], reported_by=actor,
                    reviewed_by=resolver, reviewed_at=end, decision_reason=o['reason'], permitted_consequence='DOCUMENTED_CORRECTION',
                    allocation_history_snapshot=[dict(allocationId=prior_allocation, slotId=previous['uuid'],
                        startTime=self.time(session['entry']), endTime=self.time(session['entry'], 10))],
                    idempotency_key='CUSTOMER-DEMO-V1/' + o['key'], version=1, created_at=at, updated_at=end))
            elif o['kind'] == 'OVERRIDE':
                incident_key = o['key'].replace('OVERRIDE-', 'INCIDENT-')
                self.add('04-operations', 'slot_override_audits', o['key'], dict(**common,
                    incident_id=self.get('ops', incident_key)['uuid'], session_id=session['uuid'] if session else None,
                    reservation_id=reservation['uuid'] if reservation else None, slot_id=slot['uuid'], previous_slot_id=self.recovery_slot(o['site'])['uuid'],
                    actor_user_id=actor, approved_condition='GATE_MISMATCH_RECOVERY', reason=o['reason'], previous_state=o['before'],
                    resulting_effect=o['after'], override_status='APPLIED', idempotency_key='CUSTOMER-DEMO-V1/' + o['key'], created_at=at))
                self.add('04-operations', 'conflict_recovery_records', 'RECOVERY-' + o['key'], dict(**self.scope(o['site']),
                    reservation_id=reservation['uuid'], incident_id=self.get('ops', incident_key)['uuid'], original_slot_id=self.recovery_slot(o['site'])['uuid'],
                    candidate_slot_id=slot['uuid'], recovery_action='ASSIGN_ALTERNATIVE', actor_user_id=actor, reason=o['reason'],
                    prior_allocation_revision=1, resulting_allocation_id=session['allocation'], idempotency_key='CUSTOMER-DEMO-V1/' + o['key'], created_at=at))
            elif o['kind'] == 'FINE':
                require(self.keys.get(o['key']) == o['uuid'], 'Fine case not linked to settled session fine')
            elif o['kind'] == 'APPEAL':
                fine_case = next(c for c in self.data['ops'] if c['kind'] == 'FINE' and c['session'] == o['session'])
                pay = self.get('payments', session['payment'])
                refund = next(r for r in self.data['refunds'] if r['payment'] == pay['key'])
                self.add('04-operations', 'financial_appeals', o['key'], dict(**common, appeal_number='CD-' + o['key'],
                    driver_account_id=self.aid(session['driver']), target_type='PAID_CHECKOUT_FINE', target_id=fine_case['uuid'],
                    session_id=session['uuid'], session_fine_id=fine_case['uuid'], payment_order_id=pay['uuid'], payment_collection_id=pay['tx'],
                    idempotency_key='CUSTOMER-DEMO-V1/' + o['key'], reason=o['reason'], requested_adjustment_amount=o['amount'],
                    approved_adjustment_amount=o['amount'], status='ACCEPTED', resolution_mode='SETTLED_REFUND_REQUESTED',
                    pre_cutoff_waived_amount=0, outstanding_adjustment_amount=0, refund_request_id=refund['uuid'], refund_status_snapshot='REFUND_COMPLETED',
                    assigned_operator_id=self.uid(site['operator']), escalated_to_owner=True, decision_note=o['reason'], decided_by=resolver,
                    decided_at=end, created_at=at, updated_at=self.refund_time(refund), version=1))
                for suffix, previous, status, instant, who in [('submitted', None, 'SUBMITTED', at, self.uid(session['driver'])),
                                                             ('accepted', 'SUBMITTED', 'ACCEPTED', end, resolver)]:
                    self.add('04-operations', 'financial_appeal_history', o['key'] + '/' + suffix, dict(appeal_id=o['uuid'], actor_id=who,
                        actor_role='DRIVER' if suffix == 'submitted' else 'BUSINESS_OWNER', from_status=previous, to_status=status,
                        action=suffix.upper(), note=o['reason'], created_at=instant))
            elif o['kind'] == 'SUPPORT':
                requester = self.uid(session['driver']) if session else actor
                self.add('02-facility', 'support_tickets', o['key'] + '/facility', dict(**common, user_id=requester,
                    subject=o['reason'], message=o['reason'], booking_id=reservation['uuid'] if reservation else None,
                    status='resolved', created_at=at, updated_at=end))
                self.add('05-notification', 'support_tickets', o['key'], dict(**common, ticket_number='CD-' + o['key'], requester_id=requester,
                    category='GENERAL_INQUIRY', subject=o['reason'], description=o['reason'], priority='MEDIUM', status='RESOLVED',
                    assigned_to=resolver, resolution_notes='Đã hỗ trợ và xác nhận thông tin.', resolved_at=end, created_at=at, updated_at=end))
                for suffix, who, role, instant, message in [('request', requester, 'DRIVER', at, o['reason']),
                                                          ('reply', resolver, 'SITE_OPERATOR', end, 'Đã hỗ trợ và xác nhận thông tin.')]:
                    self.add('05-notification', 'support_ticket_messages', o['key'] + '/' + suffix, dict(ticket_id=o['uuid'],
                        sender_id=who, sender_role=role, message=message, created_at=instant))
            else:
                raise ValueError('Unmapped operation type ' + o['kind'])
            self.add('02-facility', 'operator_audit_logs', 'OP-AUDIT-' + o['key'], dict(**self.scope(o['site']), actor_id=actor,
                actor_role=self.get('accounts', o['actor'])['role'], action=o['kind'], target_entity=o['kind'], target_id=o['uuid'],
                reason=o['reason'], created_at=at))
            self.add('02-facility', 'operator_notifications', 'OP-NOTIFY-' + o['key'], dict(**self.scope(o['site']),
                recipient_id=self.uid(site['operator']), notification_type=o['kind'], title=o['kind'], message=o['reason'],
                related_entity_id=o['uuid'], is_read=True, created_at=end))

    def notifications(self):
        for n in self.data['notifications']:
            self.add('05-notification', 'durable_notifications', n['key'], dict(id=n['uuid'], originating_event=n['event'],
                idempotency_key='CUSTOMER-DEMO-V1/' + n['key'], recipient_id=self.uid(n['recipient']), channel='IN_APP', template_code=n['event'],
                title='Thông tin đặt chỗ', message='Thông tin chuyến đỗ tại ' + self.get('sites', n['site'])['name'],
                payload=dict(siteId=self.scope(n['site'])['site_id'], reservationId=self.get('bookings', n['ref'])['uuid'], fixture='CUSTOMER-DEMO-V1'),
                is_read=n['read'], read_at=self.time(n['at'], 5) if n['read'] else None, status='DELIVERED', attempts=0, max_attempts=3,
                scheduled_at=self.time(n['at']), delivered_at=self.time(n['at']), created_at=self.time(n['at']), updated_at=self.time(n['at'])))
        for a in self.data['audit']:
            require(a['resource'] in self.keys, 'Unresolved audit resource ' + a['resource'])
            source = ('UserService' if a['type'] in ('ACCOUNT', 'OWNER_APPLICATION') else
                      'PaymentService' if a['type'] in ('PAYMENT_ORDER', 'REFUND', 'TARIFF_REVISION') else
                      'FacilityService' if a['type'] in ('SITE', 'MAINTENANCE', 'EMERGENCY', 'SLOT_CHANGE', 'BACKUP_CHANGE') else
                      'NotificationService' if a['type'] == 'SUPPORT' else 'OperationService')
            instant = self.time(a['at'])
            if a['resource'] in self.index['ops']:
                times = self.operation_times(self.get('ops', a['resource']))
                instant = times[1 if a['action'].endswith('_RESOLVED') else 0]
            if a['resource'] in self.index['refunds']:
                instant = self.refund_time(self.get('refunds', a['resource']))
            self.add('05-notification', 'central_audit_projections', a['key'], dict(event_id=a['uuid'], originating_service=source,
                actor_id=self.uid(a['actor']), actor_role=self.get('accounts', a['actor'])['role'], action=a['action'],
                resource_type=a['type'], resource_id=self.keys[a['resource']], details=dict(SeedNamespace=str(NAMESPACE),
                    Fixture='CUSTOMER-DEMO-V1', BusinessKey=a['resource'], SiteId=self.scope(a['site'])['site_id'] if a['site'] else None,
                    Description=a['details'], SyntheticHistory=True), occurred_at=instant, projected_at=instant))

    def history_bindings(self):
        """Resolve fixture attribution without treating a walk-in as account-bound.

        Operations history uses reservation ownership or User registration periods.
        Keep the independently reviewed fixture driver as the expected owner, so a
        changed registration cannot silently move financial/history ownership.
        """
        sessions = {r['id']: r for r in self.rows['04-operations']['parking_sessions']['rows']}
        bookings = {r['id']: r for r in self.rows['04-operations']['reservations']['rows']}
        vehicles = self.rows['01-user']['vehicles']['rows']
        result = []
        for original in [*self.data['sessions'], *self.live]:
            session = sessions[original['uuid']]
            account = self.aid(original['driver'])
            vehicle_id = self.get('vehicles', original['vehicle'])['uuid']
            vehicle = next(v for v in vehicles if v['id'] == vehicle_id)
            require(session['normalized_plate'] == vehicle['normalized_plate'] and
                    re.sub(r'[\s.\-]', '', session['original_plate'].strip().upper()) == vehicle['normalized_plate'] and
                    re.fullmatch(r'[1-9][0-9][A-Z][0-9]{5}', vehicle['normalized_plate']) is not None and
                    session['vehicle_type'] == vehicle['vehicle_type'] == 'CAR', 'History vehicle identity mismatch')
            if session['reservation_id'] is not None:
                booking = bookings.get(session['reservation_id'])
                require(booking is not None and session['account_id'] == booking['account_id'] == account and
                        (session['tenant_id'], session['site_id']) == (booking['tenant_id'], booking['site_id']),
                        'History reservation ownership mismatch')
            else:
                require(session['account_id'] is None, 'Walk-in history must not bind a session account')
                require(vehicle['account_id'] == account and vehicle['created_at'] < session['entry_time'] and
                        (vehicle['deleted_at'] is None or session['entry_time'] < vehicle['deleted_at']),
                        'Walk-in history registration period or owner mismatch')
                overlaps = [v for v in vehicles if v['normalized_plate'] == vehicle['normalized_plate'] and
                            v['account_id'] is not None and v['account_id'] != account and
                            (vehicle['deleted_at'] is None or v['created_at'] < vehicle['deleted_at']) and
                            (v['deleted_at'] is None or vehicle['created_at'] < v['deleted_at'])]
                require(not overlaps, 'Ambiguous history registration ownership')
            result.append(dict(sessionKey=original['key'], sessionId=session['id'], siteId=session['site_id'],
                classification='RESERVATION' if session['reservation_id'] else 'WALK_IN', driverAccountId=account,
                sessionAccountId=session['account_id'], vehicleId=vehicle_id, canonicalPlate=vehicle['normalized_plate'],
                registeredAt=vehicle['created_at'], removedAt=vehicle['deleted_at'], entryTime=session['entry_time'],
                exitTime=session['exit_time']))
        require(len(sessions) == len(result), 'History fixture contains unreviewed sessions')
        return result

    def history_contract(self):
        return dict(fixture='CUSTOMER-DEMO-V1', referenceTime=utc(self.reference), includeLive=self.include_live,
            drivers=[self.aid(a['key']) for a in self.data['accounts'] if a['role'] == 'DRIVER'],
            vehicles=self.rows['01-user']['vehicles']['rows'],
            reservations=[{k: r[k] for k in ('id', 'account_id', 'tenant_id', 'site_id', 'status')}
                          for r in self.rows['04-operations']['reservations']['rows']],
            sessions=self.rows['04-operations']['parking_sessions']['rows'], expected=self.history_bindings())

    def validate_rows(self):
        all_rows = collections.defaultdict(dict)
        for phase, service in PHASES:
            for table, pack in self.rows[phase].items():
                all_rows[service][table] = pack
        for phase, service in PHASES:
            for table, pack in self.rows[phase].items():
                require(table in self.schema[service], f'Unknown table {service}/{table}')
                columns = self.schema[service][table]
                ids = set()
                for row in pack['rows']:
                    require(not (set(row) - columns.keys()), f'Unknown columns {table}: {set(row) - columns.keys()}')
                    for name, definition in columns.items():
                        upper = definition.upper()
                        if ('NOT NULL' in upper or 'PRIMARY KEY' in upper) and 'DEFAULT' not in upper:
                            require(row.get(name) is not None, f'Missing required column: {table}.{name}')
                        value = row.get(name)
                        if value is not None:
                            limit = re.search(r'VARCHAR\((\d+)\)', upper)
                            if limit:
                                require(len(value) <= int(limit[1]), f'Value too long: {table}.{name}')
                            enum = re.search(r'CHECK\s*\(\s*' + re.escape(name) + r"\s+IN\s*\(([^)]+)\)", definition, re.I)
                            if enum:
                                require(value in re.findall(r"'([^']*)'", enum[1]), f'Invalid enum: {table}.{name}')
                            fk = re.search(r'REFERENCES\s+([a-z_]+)\s*\(([a-z_]+)\)', definition, re.I)
                            if fk and fk[1] in all_rows[service]:
                                require(any(r.get(fk[2]) == value for r in all_rows[service][fk[1]]['rows']), f'Broken local FK: {table}.{name}')
                    require(row[pack['pk']] not in ids, f'Duplicate row ID in {table}')
                    ids.add(row[pack['pk']])
                # Normalize optional columns for typed, deterministic comparisons.
                union = sorted(set().union(*(r.keys() for r in pack['rows'])))
                pack['columns'] = union
                pack['rows'] = [{name: r.get(name) for name in union} for r in pack['rows']]
        paid = {p['id']: p for p in self.rows['03-payment']['payment_orders']['rows']}
        collections_by_order = collections.defaultdict(int)
        refunds = collections.defaultdict(int)
        for tx in self.rows['03-payment']['payment_transactions']['rows']:
            (collections_by_order if tx['transaction_type'] == 'PAYMENT' else refunds)[tx['payment_order_id']] += tx['amount']
        for key, total in collections_by_order.items():
            require(paid[key]['final_amount'] == total >= refunds[key], 'Compiled collection/refund imbalance')
        site_by_id = {s['uuid']: s for s in self.data['sites']}
        for phase, _ in PHASES:
            for pack in self.rows[phase].values():
                for row in pack['rows']:
                    if row.get('site_id') and row.get('tenant_id'):
                        require(row['site_id'] in site_by_id and row['tenant_id'] == site_by_id[row['site_id']]['tenantId'], 'Compiled tenant/site mismatch')
        for invoice in self.rows['03-payment']['invoices']['rows']:
            order = paid[invoice['payment_order_id']]
            snap = invoice['pricing_snapshot']
            require(invoice['site_id'] == order['site_id'] and invoice['reference_id'] == order['reference_id'] and
                    invoice['final_amount'] == order['final_amount'] == snap['FinalTotalAmount'] and snap['AccountId'] == order['account_id'] and
                    invoice['base_parking_fee'] + invoice['overstay_penalty_fee'] - snap['DepositDeducted'] == invoice['final_amount'], 'Invoice/order binding or arithmetic mismatch')
        requests = {r['id']: r for r in self.rows['04-operations']['pass_subscription_requests']['rows']}
        for entitlement in self.rows['04-operations']['subscribed_vehicles']['rows']:
            request = requests.get(entitlement['subscription_id'])
            require(request is not None and request['payment_transaction_id'] == entitlement['transaction_id'] and
                    request['active_at'] == entitlement['active_at'] and request['expire_at'] == entitlement['expire_at'] and
                    request['license_plate'] == entitlement['license_plate'] and paid[request['payment_order_id']]['reference_id'] == request['id'], 'Entitlement/workflow/payment binding mismatch')
        history = {b['sessionId']: b for b in self.history_bindings()}
        session_by_id = {s['id']: s for s in self.rows['04-operations']['parking_sessions']['rows']}
        allocations = collections.defaultdict(list)
        by_session = collections.defaultdict(list)
        for a in self.rows['04-operations']['slot_allocations']['rows']:
            session = session_by_id[a['parking_session_id']]
            require(a['site_id'] == session['site_id'] and a['reservation_id'] == session['reservation_id'] and
                    session['entry_time'] <= a['allocated_start_time'] < a['allocated_end_time'] and
                    (session['exit_time'] is None or a['allocated_end_time'] <= session['exit_time']), 'Allocation/session timeline mismatch')
            allocations[a['slot_id']].append((a['allocated_start_time'], a['allocated_end_time']))
            by_session[session['id']].append(a)
        for spans in allocations.values():
            spans.sort()
            require(all(a[1] <= b[0] for a, b in zip(spans, spans[1:])), 'Compiled slot allocation overlap')
        for session in session_by_id.values():
            spans = sorted(by_session[session['id']], key=lambda a: a['allocated_start_time'])
            require(spans and spans[0]['allocated_start_time'] == session['entry_time'] and
                    all(a['allocated_end_time'] == b['allocated_start_time'] for a, b in zip(spans, spans[1:])) and
                    spans[-1]['slot_id'] == session['current_slot_id'] and
                    (not session['exit_time'] or spans[-1]['allocated_end_time'] == session['exit_time']), 'Incomplete allocation history')
        for preparation in self.rows['04-operations']['session_checkout_preparations']['rows']:
            session = session_by_id[preparation['session_id']]
            require(session['entry_time'] <= preparation['cutoff_at'] <= session['exit_time'], 'Checkout cutoff outside session')
            if preparation['payment_order_id']:
                order = paid[preparation['payment_order_id']]
                require(order['reference_id'] == session['id'] and order['account_id'] == history[session['id']]['driverAccountId'] and
                        (order['tenant_id'], order['site_id']) == (session['tenant_id'], session['site_id']) and
                        preparation['cutoff_at'] <= session['checkout_paid_at'] <= session['exit_time'], 'Checkout/order binding mismatch')
        fines = {f['id']: f for f in self.rows['04-operations']['session_fines']['rows']}
        for fine in fines.values():
            session = session_by_id[fine['session_id']]
            require(fine['account_id'] == history[session['id']]['driverAccountId'] and
                    (fine['tenant_id'], fine['site_id']) == (session['tenant_id'], session['site_id']),
                    'Fine/history owner binding mismatch')
        refund_by_id = {r['id']: r for r in self.rows['03-payment']['refund_requests']['rows']}
        for appeal in self.rows['04-operations']['financial_appeals']['rows']:
            refund = refund_by_id[appeal['refund_request_id']]
            fine = fines[appeal['session_fine_id']]
            session = session_by_id[appeal['session_id']]
            order = paid[appeal['payment_order_id']]
            require(appeal['driver_account_id'] == fine['account_id'] == order['account_id'] ==
                    history[session['id']]['driverAccountId'] and
                    fine['session_id'] == session['id'] and order['reference_id'] == session['id'] and
                    refund['tenant_id'] == order['tenant_id'] and
                    appeal['payment_collection_id'] == refund['source_collection_id'] and
                    refund['source_reference_type'] == 'FINANCIAL_APPEAL' and refund['source_reference_id'] == appeal['id'] and
                    (appeal['tenant_id'], appeal['site_id']) == (session['tenant_id'], session['site_id']),
                    'Appeal/refund owner binding mismatch')
            require(appeal['decided_at'] <= refund['created_at'] and appeal['approved_adjustment_amount'] == refund['amount'] and
                    appeal['payment_order_id'] == refund['payment_order_id'], 'Refund precedes appeal decision or mismatches amount/order')

    def verify_models(self):
        hashes = {}
        for kind, filename in [('basement', 'underground_parking_lot.glb'), ('outdoor', 'outdoor_parking_lot.glb')]:
            path = ROOT / 'FE/public/models/parking' / filename
            data = path.read_bytes()
            require(data[:4] == b'glTF' and struct.unpack_from('<I', data, 4)[0] == 2, 'Invalid GLB')
            model = json.loads(data[20:20 + struct.unpack_from('<I', data, 12)[0]])
            parents = {child: i for i, node in enumerate(model['nodes']) for child in node.get('children', [])}
            bays = {}
            for i, node in enumerate(model['nodes']):
                name = node.get('name', '')
                if not re.fullmatch(r'(CarParkingSpace_\d+|PARKING_EV_CAR_\d+|B\d+_(EV_)?CAR_\d+)([. ]\d+)*', name, re.I):
                    continue
                p = i
                while p in parents:
                    p = parents[p]
                    floor = model['nodes'][p].get('name', '')
                    if floor in ('OutdoorParking', 'Floor_B1', 'Floor_B2'):
                        break
                require(name not in bays, 'Ambiguous GLB bay names')
                bays[name] = (floor, 'EV' if re.search('EV_CAR', name, re.I) else 'STANDARD')
            require(len(bays) == 48, 'Model no longer contains the reviewed 48 bays')
            for site in (s for s in self.data['sites'] if s['type'] == kind):
                expected = {s['node']: (s['floor'], s['kind']) for s in self.data['slots'] if s['site'] == site['key']}
                require(bays == expected, 'GLB node/floor/type differs from reviewed manifest')
            hashes[str(path.relative_to(ROOT)).replace('\\', '/')] = file_hash(path)
        return hashes

    def summary(self, source_hashes):
        transactions = self.rows['03-payment']['payment_transactions']['rows']
        collected = sum(t['amount'] for t in transactions if t['transaction_type'] == 'PAYMENT')
        refunded = sum(t['amount'] for t in transactions if t['transaction_type'] == 'REFUND')
        return dict(fixture='CUSTOMER-DEMO-V1', namespace=str(NAMESPACE), referenceTime=utc(self.reference),
            historyRebase=dict(mode='VIETNAM_CALENDAR_DAYS', timeZone='Asia/Ho_Chi_Minh',
                               days=self.history_shift_days, liveTiming='EXACT_REFERENCE_TIME'),
            includeLive=self.include_live, sourceHashes=source_hashes,
            counts={phase: {t: len(p['rows']) for t, p in tables.items()} for phase, tables in self.rows.items()},
            financials=dict(currency='VND', grossCollected=collected, refunded=refunded, netCollected=collected-refunded,
                            workbookNet=180042000, deltaFromWorkbook=collected-refunded-180042000),
            pricingAdjustments=self.deltas,
            bindingAdjustments=[dict(subscription=s['key'], workbookEntitlementId=s['uuid'], runtimeEntitlementId=s['request'],
                                     reason='Runtime entitlement and workflow use the same SubscriptionId') for s in self.data['subscriptions']],
            unpaidDepositAdjustments=[dict(reservation=b['key'], workbookCollectedDeposit=0, runtimeRequiredDeposit=b['amount'],
                                          reason='DepositAmount is the quoted requirement; no successful collection exists')
                                      for b in self.data['bookings'] if b['status'] == 'EXPIRED'],
            onboardingTenantBindings=[dict(site=s['key'], workbookTenantId=s['workbookTenantId'], runtimeTenantId=s['tenantId'],
                applicationId=s['uuid'], siteId=s['uuid'], reason='User publication evidence requires application, tenant and site IDs to match') for s in self.data['sites']],
            operationTimelineAdjustments=[dict(case=o['key'], workbookStart=self.time(o['at']), workbookEnd=self.time(o['end']),
                compiledStart=self.operation_times(o)[0], compiledEnd=self.operation_times(o)[1]) for o in self.data['ops']
                if self.operation_times(o) != (self.time(o['at']), self.time(o['end']))],
            structureTransitions=[dict(case=o['key'], type=o['kind'], before=self.get('slots',o['slot'])['kind'] if o['kind']=='SLOT_CHANGE' else 3,
                intermediate='VIP' if o['kind']=='SLOT_CHANGE' else 4, restored=self.get('slots',o['slot'])['kind'] if o['kind']=='SLOT_CHANGE' else 3,
                reason='Supported slot type/backup change and explicit restoration; no owner feature/geometry edits')
                for o in self.data['ops'] if o['kind'] in ('SLOT_CHANGE','BACKUP_CHANGE')],
            refundTimelineAdjustments=[dict(refund=r['key'], workbook=self.time(r['at']), compiled=self.refund_time(r),
                reason='Refund settlement follows accepted appeal decision') for r in self.data['refunds'] if self.refund_time(r) != self.time(r['at'])],
            accounts=[dict(key=a['key'], name=a['name'], email=a['email'], role=a['role'], userId=a['user'], accountId=a['account'],
                           site=a.get('site'), tenant=a.get('tenant')) for a in self.data['accounts']],
            historyBindings=self.history_bindings(),
            sites=self.data['sites'], live=self.live,
            historicalBookingBranch='SUPPORTED_LEGACY_TERMS',
            limitations=['Synthetic local history; no verified gateway collection proof or outbound delivery.',
                        'Reference map pins and a 48-bay demo layout, not verified real facility layouts.',
                        'Live checkout deposit forwarding and history UI gaps are outside this seed.',
                        'DB execution, browser mapping and fresh API workflows need rehearsal after Apply.'])


def sql_literal(value):
    # Standard-conforming strings; no interpolation into SQL identifiers.
    return "'" + value.replace("'", "''") + "'"


def expected_query(table, pack):
    require(re.fullmatch('[a-z_]+', table) is not None, 'Untrusted table name')
    require(all(re.fullmatch('[a-z_][a-z0-9_]*', c) for c in pack['columns']), 'Untrusted column name')
    columns = ','.join(pack['columns'])
    return f'SELECT {columns} FROM jsonb_populate_recordset(NULL::public.{table},{sql_literal(canonical(pack["rows"]))}::jsonb)'


def sql_for(phase, service, tables, mode):
    require(mode in ('check', 'verify', 'apply'), 'Unknown SQL mode')
    body = ["BEGIN" + (' READ ONLY;' if mode != 'apply' else ';'),
            "SET LOCAL search_path=pg_catalog,public; SET LOCAL standard_conforming_strings=on;",
            "SET LOCAL lock_timeout='5s'; SET LOCAL statement_timeout='120s';",
            "DO $guard$ BEGIN IF current_database()<>" + sql_literal('smartpark_' + service) +
            " OR current_user<>" + sql_literal('smartpark_' + service) + " THEN RAISE EXCEPTION 'Unexpected DB identity'; END IF; "
            "IF EXISTS(SELECT FROM pg_stat_activity WHERE datname=current_database() AND pid<>pg_backend_pid() "
            "AND backend_type='client backend') THEN RAISE EXCEPTION 'Target must have no other client connections'; END IF; END $guard$;"]
    if mode == 'apply':
        body.append('LOCK TABLE ' + ','.join('public.' + t for t in tables) + ' IN SHARE ROW EXCLUSIVE MODE;')
    tag = '$seed_' + digest(tables) + '$'
    require(tag not in canonical(tables), 'SQL block delimiter collision')
    body.append(f'DO {tag} DECLARE n bigint; d bigint; present bigint:=0; expected bigint:=0; BEGIN')
    for table, pack in tables.items():
        columns = ','.join(pack['columns'])
        pk = pack['pk']
        remove = " - 'password_hash'" if table == 'users' else ''
        body.append(f'WITH e AS ({expected_query(table, pack)}), p AS (SELECT {columns} FROM public.{table}) '
                    f'SELECT count(p.{pk}),count(*) FILTER(WHERE p.{pk} IS NOT NULL AND '
                    f'(to_jsonb(p){remove}) IS DISTINCT FROM (to_jsonb(e){remove})) INTO n,d '
                    f'FROM e LEFT JOIN p ON p.{pk}=e.{pk}; '
                    f"IF d<>0 THEN RAISE EXCEPTION '{table}: identity, binding, timeline or state changed; preserve and reconcile'; END IF; "
                    f'present:=present+n; expected:=expected+{len(pack["rows"])};')
        conditions = NATURAL_KEYS.get(table, [])
        if conditions:
            condition = ' OR '.join('(' + c + ')' for c in conditions)
            body.append(f'IF EXISTS(WITH e AS ({expected_query(table, pack)}) SELECT FROM e JOIN public.{table} p '
                        f'ON ({condition}) AND p.{pk}<>e.{pk}) '
                        f"THEN RAISE EXCEPTION '{table}: natural key or scope collision; preserve existing rows'; END IF;")
        if table == 'support_tickets' and service == 'notification':
            body.append(f'IF EXISTS(WITH e AS ({expected_query(table, pack)}) SELECT FROM e JOIN public.{table} p '
                        f'ON p.ticket_number=e.ticket_number AND p.{pk}<>e.{pk}) '
                        "THEN RAISE EXCEPTION 'Support ticket number collision'; END IF;")
    body.append("IF present<>0 AND present<>expected THEN RAISE EXCEPTION 'Partial phase: refuse to repair missing rows'; END IF;")
    if mode == 'verify':
        body.append("IF present<>expected THEN RAISE EXCEPTION 'Fixture phase is missing'; END IF;")
    if service == 'operations':
        body.append("IF (SELECT count(*) FROM pg_constraint WHERE (conrelid,conname) IN "
                    "(('public.operational_policies'::regclass,'operational_policy_effective_scope'),"
                    "('public.reservations'::regclass,'no_overlapping_reservations_per_site_plate'),"
                    "('public.slot_allocations'::regclass,'no_overlapping_slot_allocations')) AND convalidated)<>3 "
                    "OR NOT EXISTS(SELECT FROM pg_index WHERE indexrelid=to_regclass('public.uq_parking_sessions_live_plate') "
                    "AND indisvalid AND indisunique) THEN RAISE EXCEPTION 'Operations concurrency constraints missing'; END IF;")
        pack = tables['operational_policies']
        body.append(f'IF EXISTS(WITH e AS ({expected_query("operational_policies", pack)}) '
                    'SELECT FROM public.operational_policies p JOIN e ON p.tenant_id IS NOT DISTINCT FROM e.tenant_id '
                    'AND p.site_id IS NOT DISTINCT FROM e.site_id AND p.id<>e.id '
                    'WHERE (p.version=e.version OR (p.is_active AND e.is_active AND '
                    "tstzrange(p.effective_from,p.effective_until,'[)') && tstzrange(e.effective_from,e.effective_until,'[)')))) "
                    "THEN RAISE EXCEPTION 'Conflicting policy history: use an isolated compatible target; do not overwrite defaults'; END IF;")
        # Detect live plate conflicts before any service writes.
        pack = tables['parking_sessions']
        body.append(f'IF EXISTS(WITH e AS ({expected_query("parking_sessions", pack)}) SELECT FROM e '
                    'JOIN public.parking_sessions p ON p.normalized_plate=e.normalized_plate AND p.id<>e.id '
                    'WHERE e.exit_time IS NULL AND p.exit_time IS NULL) '
                    "THEN RAISE EXCEPTION 'Live plate already present'; END IF;")
    if service == 'facility':
        body.append("IF (SELECT count(*) FROM pg_trigger WHERE (tgrelid,tgname) IN "
                    "(('public.parking_sites'::regclass,'discovery_public_site_edited'),"
                    "('public.tenants'::regclass,'discovery_tenant_changed'),"
                    "('public.facility_discovery_publications'::regclass,'discovery_membership_changed')) "
                    "AND tgenabled IN ('O','A'))<>3 OR NOT EXISTS(SELECT FROM public.facility_discovery_version "
                    "WHERE singleton AND revision IS NOT NULL) THEN RAISE EXCEPTION 'Discovery migrations/triggers missing'; END IF;")
    if service == 'user':
        body.append("IF EXISTS(SELECT FROM information_schema.columns WHERE table_schema='public' AND table_name='operator_grants' "
                    "AND column_name='permissions') THEN RAISE EXCEPTION 'User authorization migration missing'; END IF;")
    if mode == 'apply':
        body.append('IF present=0 THEN')
        for table, pack in tables.items():
            body.append(f'INSERT INTO public.{table} ({",".join(pack["columns"])}) {expected_query(table, pack)};')
        body.append('END IF;')
    body.append(f"RAISE NOTICE 'Phase validated'; END {tag};")
    # Read the state again after commit; only this marker confirms SQL command completion.
    body.append('COMMIT;')
    if mode == 'check':
        terms = []
        for table, pack in tables.items():
            terms.append(f'(SELECT count(*) FROM public.{table} p JOIN ({expected_query(table, pack)}) e ON p.{pack["pk"]}=e.{pack["pk"]})')
        body.append("SELECT CASE WHEN " + '+'.join(terms) + "=0 THEN 'FRESH' ELSE 'EXACT' END;")
    else:
        body.append("SELECT '" + phase + '/' + mode.upper() + "';")
    return '\n'.join(body) + '\n'


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--reference-time')
    parser.add_argument('--without-live', action='store_true')
    parser.add_argument('--probes', action='store_true')
    parser.add_argument('--pricing', type=pathlib.Path)
    parser.add_argument('--output', type=pathlib.Path, required=True)
    args = parser.parse_args()
    compiler = Compiler(reference=args.reference_time, include_live=not args.without_live)
    model_hashes = compiler.verify_models()
    args.output.mkdir(parents=True, exist_ok=True)
    if args.probes:
        (args.output / 'pricing-probes.json').write_text(canonical(compiler.pricing_probes()), encoding='utf-8')
        return
    require(args.pricing is not None, 'Supply production pricing output from seed-customer-demo.ps1')
    raw = json.loads(args.pricing.read_text(encoding='utf-8-sig'))
    compiler.compile(raw['calculations'])
    sources = dict(model_hashes)
    source_files = [HERE / 'manifest.json', HERE / 'compile_seed.py', ROOT / 'scripts/seed-customer-demo.ps1']
    source_files.append(HERE / 'provenance.json')
    source_files += [ROOT / path for path in (
        'src/Services/UserService/SmartParking.UserService.Application/Authorization/PublicationEvidenceHandler.cs',
        'src/Services/OperationService/SmartParking.OperationService.Domain/Reservations/EffectiveReservationPolicy.cs',
        'src/Services/OperationService/SmartParking.OperationService.Domain/Reservations/PolicyBound.cs',
        'src/Services/OperationService/SmartParking.OperationService.Application/Passes/PassPlanSnapshot.cs',
        'src/Services/OperationService/SmartParking.OperationService.Application/Passes/PassFinancialTermsSnapshot.cs',
        'src/Services/OperationService/SmartParking.OperationService.Application/Passes/ListOwnPassSubscriptionsHandler.cs',
        'src/Services/OperationService/SmartParking.OperationService.Application/Passes/RecordPassSubscriptionPaymentHandler.cs',
        'src/Services/OperationService/SmartParking.OperationService.Application/Reservations/AcceptedProtectionEvidence.cs',
        'docs/03-design/api/driver-parking-history-api-design.md',
        'src/Services/OperationService/SmartParking.OperationService.Persistence/Repositories/ParkingSessionRepository.cs',
        'src/Services/UserService/SmartParking.UserService.Application/Usecase/Vehicles/Queries/SearchOwnParkingHistoryQueryHandler.cs',
        'src/Services/UserService/SmartParking.UserService.Persistence/Repositories/VehicleRepository.cs',
        'src/Services/OperationService/SmartParking.OperationService.Application/Usecase/Appeals/SubmitFinancialAppealCommandHandler.cs',
        'src/Services/OperationService/SmartParking.OperationService.Application/Usecase/Appeals/DecideFinancialAppealCommandHandler.cs',
        'src/Services/OperationService/SmartParking.OperationService.Application/Usecase/ReservationGate/SimulatePaidGateDepartureCommandHandler.cs',
        'src/Services/PaymentService/SmartParking.PaymentService.Domain/Entities/InvoicePricingSnapshot.cs',
        'src/Services/PaymentService/SmartParking.PaymentService.Domain/Entities/InvoiceLineItem.cs',
        'src/Services/PaymentService/SmartParking.PaymentService.Persistence/Adapters/TariffSnapshotParser.cs')]
    source_files += [ROOT / 'scripts/database/microservices' / name for names in DDL.values() for name in names]
    for path in source_files:
        sources[str(path.relative_to(ROOT)).replace('\\', '/')] = file_hash(path)
    sources.update(raw['assemblyHashes'])
    summary = compiler.summary(sources)
    provenance = json.loads((HERE / 'provenance.json').read_text(encoding='utf-8'))
    require(provenance['manifestSha256'] == file_hash(HERE / 'manifest.json'), 'Frozen manifest differs from the reviewed snapshot; reconcile provenance before proceeding')
    summary['provenance'] = provenance
    sql_hashes = {}
    for phase, service in PHASES:
        for mode in ('check', 'verify', 'apply'):
            filename = f'{phase}.{mode}.sql'
            content = sql_for(phase, service, compiler.rows[phase], mode)
            (args.output / filename).write_text(content, encoding='utf-8', newline='\n')
            sql_hashes[filename] = hashlib.sha256(content.encode('utf-8')).hexdigest()
    summary['sqlHashes'] = sql_hashes
    summary['planHash'] = digest(dict(summary=summary, rows=compiler.rows))
    (args.output / 'preview.json').write_text(json.dumps(summary, ensure_ascii=False, indent=2), encoding='utf-8')
    (args.output / 'history-contract.json').write_text(canonical(compiler.history_contract()), encoding='utf-8')
    bindings = {f'DiscoveryPricing__SiteTenants__{s["uuid"]}': s['tenantId'] for s in compiler.data['sites']}
    (args.output / 'pricing-bindings.json').write_text(json.dumps(bindings, indent=2), encoding='utf-8')
    payments = compiler.rows['03-payment']['payment_orders']['rows']
    for filename, records in [('payment-reconciliation.csv', [dict(paymentId=p['id'], accountId=p['account_id'], siteId=p['site_id'],
                                      type=p['order_type'], referenceId=p['reference_id'], gross=p['amount'], depositDeducted=p['deposit_deducted'],
                                      due=p['final_amount'], status=p['status']) for p in payments]),
                              ('subscription-bindings.csv', summary['bindingAdjustments']),
                              ('history-bindings.csv', summary['historyBindings']),
                              ('onboarding-bindings.csv', summary['onboardingTenantBindings']),
                              ('pricing-adjustments.csv', summary['pricingAdjustments']),
                              ('operation-timelines.csv', summary['operationTimelineAdjustments']),
                              ('structure-transitions.csv', summary['structureTransitions']),
                              ('refund-timelines.csv', summary['refundTimelineAdjustments']),
                              ('unpaid-deposits.csv', summary['unpaidDepositAdjustments'])]:
        if records:
            with (args.output / filename).open('w', encoding='utf-8-sig', newline='') as stream:
                writer = csv.DictWriter(stream, fieldnames=list(records[0]))
                writer.writeheader()
                writer.writerows(records)
    print(canonical(dict(planHash=summary['planHash'], phases=len(PHASES), netCollected=summary['financials']['netCollected'],
                         pricingAdjustments=len(compiler.deltas))))


if __name__ == '__main__':
    try:
        main()
    except (ValueError, KeyError, OSError) as error:
        print(f'Seed compilation failed: {error}', file=sys.stderr)
        sys.exit(1)
