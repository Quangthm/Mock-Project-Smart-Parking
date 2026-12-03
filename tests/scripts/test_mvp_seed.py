"""Offline MVP seed regression tests. Requires Python 3 and pwsh on .NET 10.

Run after Preview authorization: python -m unittest discover -s tests/scripts -p test_mvp_seed.py -v
Source/preflight-only: add -k CanonicalSeedSourceTests (never executes the seed entry point).
Preview tests need PowerShell 7.6+ Core/.NET10 and remain separate from real database seed execution.
No test starts Docker or connects to a database. No third-party Python packages are needed.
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
class MvpSeedPreviewTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        (ROOT / ".cache").mkdir(exist_ok=True)
        cls.scratch = tempfile.TemporaryDirectory(prefix="mvp-seed-tests-", dir=ROOT / ".cache")
        cls.work = Path(cls.scratch.name)
        code = (
            "$ErrorActionPreference='Stop'; . " + ps_quote(ENTRY) +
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


    def assert_ok(self, result):
        self.assertEqual(result.returncode, 0, result.stderr[-3000:])
        self.assertNotIn("#< CLIXML", result.stderr)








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
        folder = self.work / "missing assemblies"
        folder.mkdir()
        entry = folder / ENTRY.name
        shutil.copyfile(ENTRY, entry)
        result = run_ps(PWSH, "& " + ps_quote(entry) + " -Preview")
        self.assertNotEqual(result.returncode, 0)
        self.assertIn("Build SmartParking.OperationService.Domain", result.stderr)
        self.assertNotIn("Docker", result.stderr)
        self.assertNotIn("GLB", result.stderr)

    def test_12_history_window_has_a_verified_lower_bound(self):
        result = run_ps(PWSH,
            "$ErrorActionPreference='Stop'; . " + ps_quote(ENTRY) +
            " -Preview -ReferenceTime '" + REFERENCE + "' *> $null; "
            "$t=[DateTimeOffset]'" + REFERENCE + "'; $p=New-PreviewPolicy $t; $p.begins=$t.AddHours(-52); "
            "$compressed=New-Ledger $data $t $p.begins @($p); "
            "if($compressed.reservations.Count -ne 131){throw 'Incomplete compressed ledger'}; "
            "$p.begins=$t.AddHours(-51); try { $null=New-Ledger $data $t $p.begins @($p); throw 'MISSING_HISTORY_GUARD' } "
            "catch {if($_.Exception.Message -notlike '*Strategy A cannot fit*'){throw}}; 'HISTORY_BOUNDARY_OK'"
        )
        self.assert_ok(result)
        self.assertIn("HISTORY_BOUNDARY_OK", result.stdout)


@unittest.skipUnless(PWSH, "PowerShell 7.6+ required")
class CanonicalSeedSourceTests(unittest.TestCase):
    def test_canonical_files_match_approved_upstream(self):
        for file in ("scripts/seed-mvp-data.ps1", "scripts/database/seeds/mvp/01-user.sql",
                     "docs/04-testing/SmartParking-MVP-Seed-Demo-Guide.md", "ai/tasks/active/SESSION-20261128-mvp-seed.md"):
            with self.subTest(file=file):
                expected = subprocess.check_output(["git", "show", "64c0e9e4:" + file], cwd=ROOT)
                self.assertEqual((ROOT / file).read_bytes(), expected)
        self.assertFalse((ROOT / "scripts/seed-mvp-data.core.ps1").exists())

    def test_canonical_runtime_and_syntax_without_execution(self):
        source = ENTRY.read_text(encoding="utf-8-sig")
        self.assertTrue(source.startswith("#requires -Version 7.6\n#requires -PSEdition Core\n"))
        result = run_ps(PWSH,
            "$tokens=$null; $errors=$null; [void][System.Management.Automation.Language.Parser]::ParseFile("
            + ps_quote(ENTRY) + ",[ref]$tokens,[ref]$errors); if($errors.Count){throw ($errors.Message -join ';')}; 'SYNTAX_OK'")
        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertIn("SYNTAX_OK", result.stdout)

    def test_f15_pinned_readonly_verifier_and_failure_before_prerequisites(self):
        # Invoke only exact AST-extracted functions; never execute the seed entry point.
        with tempfile.TemporaryDirectory(prefix="seed-f15-", dir=ROOT / ".cache") as scratch:
            script_dir = Path(scratch) / "scripts"
            schema_dir = script_dir / "database/test"
            schema_dir.mkdir(parents=True)
            shutil.copyfile(ROOT / "scripts/database/test/verify-user-access-schema.sql", schema_dir / "verify-user-access-schema.sql")
            harness = script_dir / "preflight.ps1"
            code = r'''
$ErrorActionPreference='Stop'
$tokens=$null; $errors=$null
$ast=[System.Management.Automation.Language.Parser]::ParseFile(__ENTRY__,[ref]$tokens,[ref]$errors)
$definitions=[Collections.Generic.List[string]]::new()
foreach($name in @('Invoke-Database','Get-SeedSchemaState','Initialize-SeedSchemas')) {
    $node=$ast.Find({param($n) $n -is [System.Management.Automation.Language.FunctionDefinitionAst] -and $n.Name -eq $name},$true)
    if(!$node){throw 'Missing canonical function'}
    $definitions.Add($node.Extent.Text)
}
$functionsFile=Join-Path $PSScriptRoot 'canonical-functions.ps1'
[IO.File]::WriteAllText($functionsFile,($definitions -join "`n"))
. $functionsFile
$dockerContext='pinned-test-context'
$containers=@{'user-db'='pinned-user';'facility-db'='pinned-facility';'payment-db'='pinned-payment';'operations-db'='pinned-operations'}
$IsolatedProject='synthetic-project'; $Reset=$false
$root=Split-Path $PSScriptRoot; $envFile=Join-Path $root '.env'
$calls=[Collections.Generic.List[object]]::new()
$state='ready'; $failVerifier=$false
function docker {
    $sql=$input -join "`n"
    if($args[0] -cne '--context' -or $args[1] -cne $dockerContext -or $args[2] -cne 'exec' -or
        $args[4] -notin $containers.Values -or $args -notcontains 'ON_ERROR_STOP=1') {throw 'Unpinned SQL invocation'}
    $calls.Add(@{Sql=$sql;Container=$args[4]})
    $global:LASTEXITCODE=0
    if($sql -match 'BEGIN READ ONLY;') {
        if($args[4] -cne 'pinned-user'){throw 'Verifier sent to wrong container'}
        if($failVerifier){$global:LASTEXITCODE=1}
        return
    }
    if($sql -notmatch '^SELECT CASE WHEN NOT EXISTS'){throw 'Unexpected SQL or prerequisite write'}
    if($args[4] -ceq 'pinned-user'){return $state}
    return 'ready'
}
function Get-Process {throw 'Prerequisite process must not launch'}
if((Get-SeedSchemaState 'user-db') -cne 'ready'){throw 'Ready state lost'}
if(@($calls.Where({$_.Sql -match 'BEGIN READ ONLY;'})).Count -ne 1){throw 'Populated User verifier not called'}
$calls.Clear(); $state='empty'
if((Get-SeedSchemaState 'user-db') -cne 'empty' -or $calls.Count -ne 1){throw 'Empty schema should bypass verifier'}
$calls.Clear(); $state='ready'; $failVerifier=$true; $rejected=$false
try{Initialize-SeedSchemas}catch{$rejected=$_.Exception.Message -like '*User schema verifier failed*'}
if(!$rejected -or $calls.Count -ne 2 -or @($calls.Where({$_.Container -cne 'pinned-user'})).Count){throw 'Verifier failure did not stop all prerequisites'}
$calls.Clear(); $failVerifier=$false
Initialize-SeedSchemas
if($calls.Count -ne 5 -or @($calls.Where({$_.Sql -match 'BEGIN READ ONLY;'})).Count -ne 1){throw 'Unexpected ready-schema preflight'}
'F15_PINNED_PREFLIGHT_OK'
'''.replace("__ENTRY__", ps_quote(ENTRY))
            harness.write_text(code, encoding="utf-8-sig")
            result = run_ps(PWSH, "& " + ps_quote(harness))
            self.assertEqual(result.returncode, 0, result.stderr)
            self.assertIn("F15_PINNED_PREFLIGHT_OK", result.stdout)


if __name__ == "__main__":
    unittest.main()
