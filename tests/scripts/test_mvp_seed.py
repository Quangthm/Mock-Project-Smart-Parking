"""Offline MVP seed regression tests. Requires Python 3 and pwsh on .NET 10.

Run: python -m unittest discover -s tests/scripts -p test_mvp_seed.py -v
Never starts Docker or connects to a database. Scratch workers exercise the launcher
without using the real seed's write path. No third-party Python packages are needed.
"""
import hashlib
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
import tempfile
import unittest
import uuid
from datetime import datetime
from decimal import Decimal

ROOT = Path(__file__).resolve().parents[2]
ENTRY = ROOT / "scripts/seed-mvp-data.ps1"
CORE = ROOT / "scripts/seed-mvp-data.core.ps1"
REFERENCE = "2026-11-28T10:00:00Z"
PWSH = shutil.which("pwsh") or shutil.which("pwsh.exe")
PS51 = shutil.which("powershell.exe") if os.name == "nt" else None
NS = uuid.UUID("9e05403d-71f1-5889-9f06-55434e65b6ee")


def ps_quote(value):
    return "'" + str(value).replace("'", "''") + "'"


def run_ps(host, code, *, env=None, input_text=None):
    # Process-scoped policy only; neither registry nor machine policy is changed.
    import base64
    code = "$ProgressPreference='SilentlyContinue'; [Console]::OutputEncoding=[Text.UTF8Encoding]::new($false);\n" + code
    encoded = base64.b64encode(code.encode("utf-16-le")).decode("ascii")
    return subprocess.run(
        [host, "-NoLogo", "-NoProfile", "-ExecutionPolicy", "Bypass",
         "-OutputFormat", "Text", "-EncodedCommand", encoded],
        cwd=ROOT, env=env, input=input_text, capture_output=True,
        encoding="utf-8", errors="strict", timeout=90,
    )


def instant(value):
    return datetime.fromisoformat(value.replace("Z", "+00:00"))


@unittest.skipUnless(PWSH, "PowerShell 7 required")
class MvpSeedTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        (ROOT / ".cache").mkdir(exist_ok=True)
        cls.scratch = tempfile.TemporaryDirectory(prefix="mvp-seed-tests-", dir=ROOT / ".cache")
        cls.work = Path(cls.scratch.name)
        code = (
            "$ErrorActionPreference='Stop'; . " + ps_quote(CORE) +
            " -Preview -ReferenceTime '" + REFERENCE + "' *> $null; "
            "@{data=$data;ledger=$ledger} | ConvertTo-Json -Depth 40 -Compress"
        )
        result = run_ps(PWSH, code)
        if result.returncode:
            raise AssertionError("Worker preview failed: " + result.stderr)
        cls.snapshot = json.loads(result.stdout, parse_float=Decimal)
        cls.data = cls.snapshot["data"]
        cls.ledger = cls.snapshot["ledger"]

    @classmethod
    def tearDownClass(cls):
        cls.scratch.cleanup()

    def scratch_entry(self, name, worker):
        folder = self.work / name
        folder.mkdir()
        shutil.copyfile(ENTRY, folder / ENTRY.name)
        if worker is not None:
            (folder / CORE.name).write_text(worker, encoding="utf-8-sig")
        return folder / ENTRY.name

    def assert_ok(self, result):
        self.assertEqual(result.returncode, 0, result.stderr[-3000:])
        self.assertNotIn("#< CLIXML", result.stderr)

    def test_01_public_entry_parses_in_both_shells(self):
        for host in filter(None, (PS51, PWSH)):
            with self.subTest(host=host):
                code = (
                    "$t=$null; $e=$null; $null=[System.Management.Automation.Language.Parser]::ParseFile("
                    + ps_quote(ENTRY) + ",[ref]$t,[ref]$e); if($e.Count){throw ($e.Message -join ';')}; 'PARSE_OK'"
                )
                result = run_ps(host, code)
                self.assert_ok(result)
                self.assertIn("PARSE_OK", result.stdout)

    def test_02_real_preview_matches_across_shells_and_offsets(self):
        outputs = []
        for host in filter(None, (PS51, PWSH)):
            for at in (REFERENCE, "2026-11-28T17:00:00+07:00"):
                with self.subTest(host=host, at=at):
                    result = run_ps(host, "& " + ps_quote(ENTRY) + " -Preview -ReferenceTime " + ps_quote(at))
                    self.assert_ok(result)
                    self.assertIn("bookings=131 visits=113 allocations=51 orders=183 transactions=162", result.stdout)
                    self.assertIn("Bến Đỗ Ven Kênh", result.stdout)
                    self.assertIn("Offline inventory only. No databases inspected or changed.", result.stdout)
                    outputs.append(re.sub(r"execution=\S+", "execution=IGNORED", result.stdout))
        self.assertTrue(all(output == outputs[0] for output in outputs))

    @unittest.skipUnless(PS51, "Windows PowerShell 5.1 required for forwarding tests")
    def test_03_pipe_preserves_switches_quotes_securestring_and_large_payload(self):
        worker = r'''
[CmdletBinding()]
param([string]$ReferenceTime,[switch]$Reset,[switch]$Preview,[string]$IsolatedProject,[securestring]$FixturePassword)
$plain=[Net.NetworkCredential]::new('', $FixturePassword).Password
$hash=[Convert]::ToHexString([Security.Cryptography.SHA256]::HashData([Text.Encoding]::UTF8.GetBytes($plain)))
@{reference=$ReferenceTime; reset=[bool]$Reset; preview=[bool]$Preview; project=$IsolatedProject; hash=$hash} | ConvertTo-Json -Compress
'''
        entry = self.scratch_entry("transport with spaces", worker)
        reference_prefix = "quote' and $(throw 'must remain data') "
        reference = reference_prefix + "x" * 70000
        code = (
            "$ErrorActionPreference='Stop'; $plain=[guid]::NewGuid().ToString('N'); "
            "$sha=[Security.Cryptography.SHA256]::Create(); "
            "$expected=[BitConverter]::ToString($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes($plain))).Replace('-',''); "
            "Write-Output ('EXPECTED='+$expected); $password=[Security.SecureString]::new(); "
            "foreach($character in $plain.ToCharArray()){$password.AppendChar($character)}; $password.MakeReadOnly(); & "
            + ps_quote(entry) + " -Preview:$false -Reset -IsolatedProject 'demo-test' -ReferenceTime "
            + "(" + ps_quote(reference_prefix) + " + ('x' * 70000)) -FixturePassword $password"
        )
        result = run_ps(PS51, code)
        self.assert_ok(result)
        lines = result.stdout.splitlines()
        received = json.loads(lines[1])
        self.assertEqual(received["hash"], lines[0].removeprefix("EXPECTED="))
        self.assertEqual(received["reference"], reference)
        self.assertEqual((received["reset"], received["preview"], received["project"]), (True, False, "demo-test"))

    @unittest.skipUnless(PS51, "Windows PowerShell 5.1 required")
    def test_04_child_console_input_remains_available(self):
        entry = self.scratch_entry("prompt", "param([switch]$Preview)\n$value=Read-Host 'Test input'; Write-Output ('INPUT='+$value)")
        result = run_ps(PS51, "& " + ps_quote(entry) + " -Preview", input_text="typed-in-parent\n")
        self.assert_ok(result)
        self.assertIn("INPUT=typed-in-parent", result.stdout)

    def test_05_invalid_arguments_and_missing_worker_fail(self):
        missing = self.scratch_entry("missing worker", None)
        for host in filter(None, (PS51, PWSH)):
            for args, error in (("-Preview -ReferenceTime '2026-11-28T10:00:00'", "explicit offset"),
                                ("-Preview -IsolatedProject 'INVALID/project'", "does not match")):
                with self.subTest(host=host, args=args):
                    result = run_ps(host, "& " + ps_quote(ENTRY) + " " + args)
                    self.assertNotEqual(result.returncode, 0)
                    self.assertIn(error, result.stderr)
            result = run_ps(host, "& " + ps_quote(missing) + " -Preview")
            self.assertNotEqual(result.returncode, 0)
            self.assertIn("worker is missing", result.stderr)

    @unittest.skipUnless(PS51, "Windows PowerShell 5.1 required")
    def test_06_missing_runtime_fails_before_worker(self):
        entry = self.scratch_entry("no runtime", "throw 'WORKER_MUST_NOT_RUN'")
        env = dict(os.environ, PATH="", ProgramFiles=str(self.work))
        result = run_ps(PS51, "& " + ps_quote(entry) + " -Preview", env=env)
        self.assertNotEqual(result.returncode, 0)
        self.assertIn("MVP seed requires PowerShell 7 running on .NET 10", result.stderr)
        self.assertNotIn("WORKER_MUST_NOT_RUN", result.stderr)

    @unittest.skipUnless(PS51, "Windows PowerShell 5.1 required")
    def test_07_child_failure_propagates_without_retry(self):
        entry = self.scratch_entry("failure", "$path=Join-Path $PSScriptRoot 'attempts'; Add-Content $path 'attempt'; throw 'EXPECTED_WORKER_FAILURE'")
        result = run_ps(PS51, "& " + ps_quote(entry))
        self.assertNotEqual(result.returncode, 0)
        self.assertIn("EXPECTED_WORKER_FAILURE", result.stderr)
        self.assertEqual((entry.parent / "attempts").read_text(encoding="utf-8").splitlines(), ["attempt"])

    def test_08_independent_uuid_and_inventory_checks(self):
        def fixture(key):
            return str(uuid.uuid5(NS, key))
        sites, accounts, vehicles = self.data["sites"], self.data["accounts"], self.data["vehicles"]
        self.assertEqual((len(sites), len(accounts), len(vehicles)), (5, 18, 16))
        all_slots = []
        for site in sites:
            self.assertEqual(site["id"], fixture("site/" + site["n"]))
            slots = [s for f in site["floors"] for s in f["slots"]]
            self.assertEqual(len(slots), site["capacity"])
            self.assertEqual(sum(s["backup"] for s in slots), site["backup"])
            for slot in slots:
                self.assertEqual(slot["id"], fixture(f"slot/{site['n']}/{slot['code']}"))
            all_slots.extend(slots)
        self.assertEqual(len({s["id"] for s in all_slots}), 256)
        self.assertEqual(len({a["email"] for a in accounts}), 18)
        self.assertEqual(len({v["canonical"] for v in vehicles}), 16)
        self.assertEqual(fixture("slot/01/CarParkingSpace_013"), "1e3b8e2e-a9ac-527f-b58b-bf6fcf26d498")

    def test_09_request_quote_collection_fingerprints_and_bindings(self):
        ledger = self.ledger
        quotes = {q["id"]: q for q in ledger["reservation_quotes"]}
        reservations = {r["id"]: r for r in ledger["reservations"]}
        orders = {o["id"]: o for o in ledger["payment_orders"]}
        transactions = {x["id"]: x for x in ledger["payment_transactions"]}
        accounts = {a["id"]: a for a in self.data["accounts"]}
        for request in ledger["reservation_requests"]:
            self.assertEqual(request["fingerprint"], hashlib.sha256(request["intent_json"].encode()).hexdigest().upper())
            row = reservations[request["reservation_id"]]
            quote = quotes[row["quote_id"]]
            intent = json.loads(request["intent_json"])
            proof = json.loads(quote["reviewed_evidence"])
            self.assertEqual(request["user_id"], accounts[row["account_id"]]["uid"])
            self.assertEqual(intent["RequestedSlotId"], row["target_slot_id"])
            self.assertEqual(proof["Binding"]["AccountId"], row["account_id"])
            self.assertEqual(proof["DepositAmount"], row["deposit_amount"])
            self.assertLess(instant(request["admitted_at"]), instant(request["overall_deadline"]))
            self.assertLess(instant(row["created_at"]), instant(quote["valid_until"]))
            if row["collection_id"]:
                tx = transactions[row["collection_id"]]
                order = orders[row["payment_order_id"]]
                paid = instant(tx["paid_at"])
                delta = paid - datetime(1, 1, 1, tzinfo=paid.tzinfo)
                ticks = (delta.days * 86400 + delta.seconds) * 10000000 + delta.microseconds * 10
                amount = format(Decimal(str(tx["amount"])).normalize(), "f")
                expected = f"{uuid.UUID(tx['id']).hex}/{uuid.UUID(order['id']).hex}/{ticks}/{amount}/VND/PAYOS"
                self.assertEqual(row["collection_fingerprint"], expected)
                self.assertEqual(tx["amount"], row["deposit_amount"])
                self.assertEqual(order["quote_id"], quote["id"])
                self.assertLess(instant(row["confirmed_at"]), instant(row["hold_expires_at"]))
        decisions = {d["id"]: d for d in ledger["account_access_decisions"]}
        for request in ledger["reservation_requests"]:
            # Rebuild the production JSON field order and DateTimeOffset formatting.
            stamp = lambda v: instant(v).isoformat()
            record = dict(WorkflowId=request["id"], UserId=request["user_id"], AccountId=request["account_id"],
                          Role="driver", Operation="CREATE_RESERVATION", AdmittedAt=stamp(request["admitted_at"]),
                          OverallDeadline=stamp(request["overall_deadline"]))
            raw = json.dumps(record, separators=(",", ":"))
            self.assertEqual(decisions[request["decision_id"]]["request_fingerprint"], hashlib.sha256(raw.encode()).hexdigest().upper())

    def test_10_sessions_money_invoices_and_schema_columns(self):
        ledger = self.ledger
        self.assertEqual(sum(x["amount"] for x in ledger["payment_transactions"] if x["status"] == "SUCCESS"), 2702000)
        self.assertEqual(sum(x["status"] == "SUCCESS" for x in ledger["payment_transactions"]), 161)
        self.assertEqual(sum(x["status"] == "PENDING" for x in ledger["payment_transactions"]), 1)
        self.assertEqual(sum(c["monthly"] for c in self.data["commercial"] if c["site"] in {p["site"] for p in self.data["purchases"]}), 2250000)
        open_sessions = [v for v in ledger["parking_sessions"] if not v["exit_time"]]
        self.assertEqual(len(open_sessions), 13)
        self.assertEqual(len({v["normalized_plate"] for v in open_sessions}), 13)
        self.assertEqual({v["current_slot_id"] for v in open_sessions if v["current_slot_id"]}, {r["id"] for r in ledger["occupied"]})
        for invoice in ledger["invoices"]:
            snapshot = json.loads(invoice["pricing_snapshot"])
            self.assertEqual(snapshot["FinalTotalAmount"], invoice["final_amount"])
            self.assertEqual(snapshot["Currency"], "VND")
        sources = {
            "01-user-access-service-db.sql": ("account_access_decisions",),
            "03b-reservation-operations-service-db.sql": ("reservation_requests", "reservations", "parking_sessions", "slot_allocations", "reservation_cancellation_evidence"),
            "04-payment-pricing-service-db.sql": ("reservation_quotes", "payment_orders", "payment_transactions", "invoices"),
        }
        for filename, tables in sources.items():
            ddl = (ROOT / "scripts/database/microservices" / filename).read_text(encoding="utf-8-sig")
            for table in tables:
                match = re.search(r"CREATE TABLE IF NOT EXISTS " + table + r"\s*\((.*?)\n\);", ddl, re.S | re.I)
                self.assertIsNotNone(match, table)
                columns = set(re.findall(r"^\s{4}([a-z_]+)\s+(?:UUID|TEXT|VARCHAR|INT|BIGINT|NUMERIC|DECIMAL|BOOLEAN|JSONB|TIMESTAMPTZ)\b", match[1], re.M | re.I))
                supplied = set().union(*(row.keys() for row in ledger[table]))
                self.assertFalse(supplied - columns, f"{table}: unknown columns {supplied - columns}")

    def test_11_missing_assemblies_fail_before_inventory_or_docker(self):
        entry = self.scratch_entry("missing assemblies", None)
        shutil.copyfile(CORE, entry.parent / CORE.name)
        result = run_ps(PWSH, "& " + ps_quote(entry) + " -Preview")
        self.assertNotEqual(result.returncode, 0)
        self.assertIn("Build SmartParking.OperationService.Domain", result.stderr)
        self.assertNotIn("Docker", result.stderr)
        self.assertNotIn("GLB", result.stderr)

    def test_12_history_window_has_a_verified_lower_bound(self):
        result = run_ps(PWSH,
            "$ErrorActionPreference='Stop'; . " + ps_quote(CORE) +
            " -Preview -ReferenceTime '" + REFERENCE + "' *> $null; "
            "$t=[DateTimeOffset]'" + REFERENCE + "'; $p=New-PreviewPolicy $t; $p.begins=$t.AddHours(-52); "
            "$compressed=New-Ledger $data $t $p.begins @($p); "
            "if($compressed.reservations.Count -ne 131){throw 'Incomplete compressed ledger'}; "
            "$p.begins=$t.AddHours(-51); try { $null=New-Ledger $data $t $p.begins @($p); throw 'MISSING_HISTORY_GUARD' } "
            "catch {if($_.Exception.Message -notlike '*Strategy A cannot fit*'){throw}}; 'HISTORY_BOUNDARY_OK'"
        )
        self.assert_ok(result)
        self.assertIn("HISTORY_BOUNDARY_OK", result.stdout)


if __name__ == "__main__":
    unittest.main()
