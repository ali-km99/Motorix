#!/usr/bin/env python3
"""Motorix — EF Core model generator (Phase 0).

Reads the canonical schema `docs/schema.sql` and emits:
  - entity classes per module (src/Modules/Motorix.Modules.*/Entities/*.cs)
  - MotorixDbContext with full fluent configuration
  - InitialCreate migration (Up = exact schema SQL, Down = reverse drops)
  - MotorixDbContextModelSnapshot (identical frozen model body)
  - Motorix.sln + project skeletons wiring (csproj)

Design rules encoded here (see docs/02 §12 + docs/07 §10):
  - entity class name == table name (1:1 parity with docs/schema.sql)
  - amounts decimal(19,4), rates decimal(19,8), ratios decimal(9,6)
  - created/updated defaults SYSUTCDATETIME(); no computed money columns
  - FKs mirror schema exactly (ON DELETE CASCADE where present, else Restrict)
Re-run after any schema change:  python3 tools/gen_ef_model.py
"""
from __future__ import annotations

import os
import re
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SCHEMA = os.path.join(ROOT, "docs", "schema.sql")

# ── module ownership (docs/02 §2 group map → docs/03 module skeleton) ────────
MODULE_TABLES = {
    "Identity": [
        "Tenants", "Users", "Permissions", "UserPermissions", "VerificationCodes",
    ],
    "Dealer": [
        # بيانات المعرض (docs/04: سيارات، عملاء)
        "CarStatuses", "Cars", "CarImages", "Features", "CarFeatureAssignments", "Customers",
    ],
    "Finance": [
        # ⭐ النواة المالية (docs/04 §2): محرّك مستندات، خزائن/لوتات، صرافة، مشتريات،
        # تكاليف/توزيع، صيانة، مصروفات، مبيعات/COGS، قيود
        "Currencies", "FxRates", "Cashboxes", "CashboxEntries", "CurrencyLots",
        "ExchangeDealDetails", "ExchangeDealAllocations",
        "FinancialDocuments", "Suppliers", "PurchaseLines", "PaymentApplications",
        "CostAllocations", "VehicleCostComponents", "LoanDetails",
        "MaintenanceCenters", "MaintenanceCenterPhones", "MaintenanceDetails",
        "ExpenseCategories", "ExpenseDetails", "SaleDetails", "InstallmentSchedules",
        "ChartOfAccounts", "JournalEntries", "JournalLines", "AccountingPeriods",
        "DocumentAttachments", "FxRevaluationRuns", "FxRevaluationRates",
        "FxRevaluationLines", "IdempotencyKeys", "DocumentCounters",
    ],
    "Marketplace": [
        "PublicShares", "ShareViews", "DealerVerifications", "VerificationDocuments",
        "DealerReviews", "ListingReports", "MarketplaceEvents",
    ],
    "Platform": [
        "SubscriptionPlans", "SubscriptionFeatures", "PlanFeatures",
        "TenantSubscriptions", "SubscriptionInvoices", "SubscriptionPayments",
    ],
}
TABLE_MODULE = {t: m for m, ts in MODULE_TABLES.items() for t in ts}
MIGRATION_ID = "20261210235900_InitialCreate"

CLR = {
    "BIGINT": ("long", "long?"),
    "INT": ("int", "int?"),
    "TINYINT": ("byte", "byte?"),
    "BIT": ("bool", "bool?"),
    "DECIMAL": ("decimal", "decimal?"),
    "DATETIME2": ("DateTime", "DateTime?"),
    "DATE": ("DateTime", "DateTime?"),
    "NVARCHAR": ("string", "string?"),
    "ROWVERSION": ("byte[]", "byte[]?"),
}

IDENT = re.compile(r"^[A-Za-z_][A-Za-z0-9_]*$")


def die(msg: str) -> None:
    print(f"GEN-ERROR: {msg}", file=sys.stderr)
    sys.exit(1)


# ────────────────────────────────────────────────────────────── parser ──────
class Column:
    def __init__(self, name, base, size, scale):
        self.name, self.base, self.size, self.scale = name, base, size, scale
        self.identity = False
        self.pk = False
        self.not_null = False
        self.default_sql = None   # raw expression after DEFAULT
        self.rowversion = base == "ROWVERSION"


class ForeignKey:
    def __init__(self, name, cols, ref_table, ref_cols, on_delete):
        self.name, self.cols, self.ref_table = name, cols, ref_table
        self.ref_cols, self.on_delete = ref_cols, on_delete


class Index:
    def __init__(self, name, table, cols, descending, unique, filter_sql):
        self.name, self.table, self.cols = name, table, cols
        self.descending, self.unique, self.filter_sql = descending, unique, filter_sql


class Table:
    def __init__(self, name):
        self.name = name
        self.columns = []
        self.fks = []
        self.checks = []          # (name, sql)
        self.indexes = []
        self.pk_cols = []


def parse_type(text):
    m = re.match(r"^([A-Z]+\d*)(?:\((MAX|\d+(?:,\d+)?)\))?$", text)
    if not m:
        die(f"unknown column type: {text}")
    base = m.group(1)
    if base not in CLR:
        die(f"unsupported column type: {text}")
    size = scale = None
    if m.group(2) and m.group(2) != "MAX":
        parts = m.group(2).split(",")
        size = int(parts[0])
        scale = int(parts[1]) if len(parts) > 1 else None
    elif m.group(2) == "MAX":
        size = "MAX"
    return base, size, scale


def strip_comment(line):
    return line.split("--", 1)[0].rstrip()


def parse_schema(path):
    with open(path, encoding="utf-8") as f:
        raw_lines = f.read().split("\n")

    tables, indexes, alters = {}, [], []
    i, n = 0, len(raw_lines)
    while i < n:
        line = raw_lines[i]
        s = strip_comment(line).strip()
        if not s:
            i += 1
            continue
        if s.upper().startswith("CREATE TABLE"):
            # collect until parens balance back to 0
            buf, depth = [], 0
            while i < n:
                cur = strip_comment(raw_lines[i]).strip()
                if cur:
                    buf.append(cur)
                    depth += cur.count("(") - cur.count(")")
                i += 1
                if depth == 0 and buf:
                    break
            parse_table(" ".join(buf), tables)
        elif s.upper().startswith("CREATE") and "INDEX" in s.upper():
            buf, depth = [], 0
            while i < n:
                cur = strip_comment(raw_lines[i]).strip()
                if cur:
                    buf.append(cur)
                    depth += cur.count("(") - cur.count(")")
                i += 1
                if ";" in cur and depth <= 0:
                    break
            parse_index(" ".join(buf), tables, indexes)
        elif s.upper().startswith("ALTER TABLE"):
            buf = []
            while i < n:
                cur = strip_comment(raw_lines[i]).strip()
                if cur:
                    buf.append(cur)
                i += 1
                if cur.endswith(";"):
                    break
            alters.append(" ".join(buf))
        else:
            i += 1

    for stmt in alters:
        m = re.match(
            r"^ALTER TABLE (\w+)\s+ADD CONSTRAINT (\w+)\s+FOREIGN KEY \(([^)]+)\)\s+"
            r"REFERENCES (\w+)\s*\(([^)]+)\)\s*(ON DELETE (CASCADE|SET NULL|NO ACTION))?\s*;?\s*$",
            stmt, re.I)
        if not m:
            die(f"unsupported ALTER statement: {stmt}")
        tbl = tables.get(m.group(1)) or die(f"ALTER on unknown table {m.group(1)}")
        add_fk(tbl, m.group(2), m.group(3), m.group(4), m.group(5), m.group(7), tables)
    return tables, indexes


def split_cols(text):
    return [c.strip().strip("[]") for c in text.split(",") if c.strip()]


def add_fk(tbl, name, cols, ref_table, ref_cols, on_delete, tables):
    if ref_table not in tables and ref_table != tbl.name:
        # forward reference (e.g. FK added via ALTER before target parsed) — checked later
        pass
    tbl.fks.append(ForeignKey(
        name, split_cols(cols), ref_table, split_cols(ref_cols),
        (on_delete or "NO ACTION").upper()))


def parse_table(stmt, tables):
    m = re.match(r"^CREATE TABLE (\w+)\s*\((.*)\)\s*;?\s*$", stmt, re.I | re.S)
    if not m:
        die(f"cannot parse CREATE TABLE: {stmt[:80]}")
    t = Table(m.group(1))
    body = m.group(2)
    # split body on commas at paren depth 0
    parts, depth, cur = [], 0, ""
    for ch in body:
        if ch == "(":
            depth += 1
        elif ch == ")":
            depth -= 1
        if ch == "," and depth == 0:
            parts.append(cur.strip())
            cur = ""
        else:
            cur += ch
    if cur.strip():
        parts.append(cur.strip())

    for part in parts:
        up = part.upper()
        if up.startswith("CONSTRAINT"):
            if "FOREIGN KEY" in up:
                mm = re.match(
                    r"CONSTRAINT (\w+)\s+FOREIGN KEY \(([^)]+)\)\s+REFERENCES (\w+)\s*\(([^)]+)\)"
                    r"\s*(ON DELETE (CASCADE|SET NULL|NO ACTION))?", part, re.I)
                if not mm:
                    die(f"bad FK in {t.name}: {part}")
                add_fk(t, mm.group(1), mm.group(2), mm.group(3), mm.group(4), mm.group(6), tables)
            elif "PRIMARY KEY" in up:
                mm = re.match(r"CONSTRAINT (\w+)\s+PRIMARY KEY \(([^)]+)\)", part, re.I)
                if not mm:
                    die(f"bad PK in {t.name}: {part}")
                t.pk_cols = split_cols(mm.group(2))
            elif "CHECK" in up:
                mm = re.match(r"CONSTRAINT (\w+)\s+CHECK \((.*)\)$", part, re.I | re.S)
                if not mm:
                    die(f"bad CHECK in {t.name}: {part}")
                t.checks.append((mm.group(1), re.sub(r"\s+", " ", mm.group(2)).strip()))
            elif "UNIQUE" in up:
                die(f"table-level UNIQUE not supported ({t.name}): {part}")
            else:
                die(f"unknown constraint in {t.name}: {part}")
        else:
            t.columns.append(parse_column(t, part))
    # inline PRIMARY KEY columns
    if not t.pk_cols:
        t.pk_cols = [c.name for c in t.columns if c.pk]
    if not t.pk_cols:
        die(f"table without PK: {t.name}")
    tables[t.name] = t


def parse_column(t, part):
    m = re.match(r"^\[?(\w+)\]?\s+([A-Z]+\d*(?:\((?:MAX|\d+(?:,\d+)?)\))?)(.*)$", part)
    if not m:
        die(f"bad column in {t.name}: {part}")
    name = m.group(1)
    if not IDENT.match(name):
        die(f"bad identifier: {name}")
    base, size, scale = parse_type(m.group(2))
    col = Column(name, base, size, scale)
    tail = m.group(3)
    up = tail.upper()
    if "AS (" in up:
        die(f"computed column not supported: {t.name}.{name}")
    if "IDENTITY" in up:
        col.identity = True
    if "NOT NULL" in up:
        col.not_null = True
    if re.search(r"\bPRIMARY KEY\b", up):
        col.pk = True
    dm = re.search(r"\bDEFAULT\b\s+(.+)$", tail, re.I)
    if dm:
        col.default_sql = dm.group(1).strip()
        # default may end with a trailing token set — trim constraint-ish leftovers
    return col


def parse_index(stmt, tables, indexes):
    m = re.match(
        r"^CREATE (UNIQUE )?INDEX (\w+) ON (\w+)\s*\((.+?)\)\s*(WHERE (.+?))?\s*;?\s*$",
        stmt, re.I | re.S)
    if not m:
        die(f"cannot parse index: {stmt[:80]}")
    unique = bool(m.group(1))
    name, table, cols_sql = m.group(2), m.group(3), m.group(4)
    filter_sql = m.group(6).strip() if m.group(6) else None
    cols, descending = [], []
    for c in split_cols(cols_sql):
        cm = re.match(r"^\[?(\w+)\]?((?:\s+DESC)?)$", c, re.I)
        if not cm:
            die(f"bad index column: {c}")
        cols.append(cm.group(1))
        descending.append(bool(cm.group(2)))
    if table not in tables:
        die(f"index on unknown table {table}")
    indexes.append(Index(name, table, cols, descending, unique, filter_sql))
    tables[table].indexes.append(indexes[-1])


# ───────────────────────────────────────────────── emission helpers ─────────
def cs_type(col):
    req, opt = CLR[col.base]
    return req if col.not_null else opt


def entity_ns(table):
    return f"Motorix.Modules.{TABLE_MODULE[table]}.Entities"


def entity_full(table):
    return f"{entity_ns(table)}.{table}"


def default_literal(col):
    """Return C# HasDefaultValue(...) argument or HasDefaultValueSql string."""
    d = col.default_sql
    if d is None:
        return None
    up = d.upper()
    if up.startswith("SYSUTCDATETIME()") or up.startswith("GETUTCDATE()"):
        return ("sql", d)
    if col.base == "BIT":
        return ("val", "true" if d.strip() == "1" else "false")
    if col.base == "TINYINT":
        return ("val", f"(byte){d.strip()}")
    if col.base == "INT":
        return ("val", d.strip())
    if col.base == "BIGINT":
        return ("val", f"{d.strip()}L")
    if col.base == "DECIMAL":
        return ("val", f"{d.strip()}m")
    if col.base == "NVARCHAR":
        return ("val", f'"{d.strip().strip(chr(39))}"')
    die(f"unsupported DEFAULT for {col.name}: {d}")
    return None


def emit_property(entity_name, col, indent):
    p = []
    t = cs_type(col)
    init = ""
    if col.not_null and col.base == "NVARCHAR":
        init = " = string.Empty;"
    elif col.not_null and col.base == "ROWVERSION":
        init = " = Array.Empty<byte>();"
    p.append(f"{indent}public {t} {col.name} {{ get; set; }}{init}")
    return p


def build_property_line(c):
    if c.base == "ROWVERSION":
        return f"entity.Property(e => e.{c.name}).IsRowVersion();"
    chain = f"entity.Property(e => e.{c.name})"
    if c.base == "NVARCHAR":
        if c.size == "MAX":
            chain += '.HasColumnType("nvarchar(max)")'
        elif c.size:
            chain += f".HasMaxLength({c.size})"
    elif c.base == "DECIMAL":
        chain += f".HasPrecision({c.size}, {c.scale})"
    elif c.base in ("DATETIME2", "DATE"):
        chain += f'.HasColumnType("{c.base.lower()}")'
    if c.identity:
        chain += ".ValueGeneratedOnAdd().UseIdentityColumn()"
    chain += ".IsRequired()" if c.not_null else ""
    d = default_literal(c)
    if d:
        chain += f'.HasDefaultValueSql("{d[1]}")' if d[0] == "sql" else f".HasDefaultValue({d[1]})"
    return chain + ";"


def emit_fluent_body_v2(tables, indent_unit="    "):
    I1 = indent_unit * 3
    I2 = I1 + indent_unit
    I3 = I2 + indent_unit
    out = [f'{I1}modelBuilder.HasAnnotation("ProductVersion", "10.0.10");', ""]
    for tname in sorted(tables):
        t = tables[tname]
        full = entity_full(tname)
        out.append(f"{I1}modelBuilder.Entity<{full}>(entity =>")
        out.append(f"{I1}{{")
        out.append(f'{I2}entity.ToTable("{tname}");')
        if len(t.pk_cols) == 1:
            out.append(f"{I2}entity.HasKey(e => e.{t.pk_cols[0]});")
        else:
            cols = ", ".join(f"e.{c}" for c in t.pk_cols)
            out.append(f"{I2}entity.HasKey(e => new {{ {cols} }});")
        for c in t.columns:
            line = build_property_line(c)
            if not c.identity and len(t.pk_cols) == 1 and c.name == t.pk_cols[0] and c.base in ("BIGINT", "INT", "TINYINT", "NVARCHAR") and not c.rowversion:
                line = line.replace(".IsRequired()", "").replace(";", ".ValueGeneratedNever().IsRequired();") \
                    if c.not_null else line.replace(";", ".ValueGeneratedNever();")
            out.append(I2 + line)
        if t.checks:
            out.append(f'{I2}entity.ToTable("{tname}", t =>')
            out.append(f"{I2}{{")
            for cname, sql in t.checks:
                out.append(f'{I3}t.HasCheckConstraint("{cname}", "{sql}");')
            out.append(f"{I2}}});")
        for ix in t.indexes:
            if len(ix.cols) == 1:
                head = f"entity.HasIndex(e => e.{ix.cols[0]})"
            else:
                cols = ", ".join(f"e.{c}" for c in ix.cols)
                head = f"entity.HasIndex(e => new {{ {cols} }})"
            chain = [head]
            if ix.unique:
                chain.append(".IsUnique()")
            if any(ix.descending):
                flags = ", ".join("true" if d else "false" for d in ix.descending)
                chain.append(f".IsDescending({flags})")
            if ix.filter_sql:
                chain.append(f'.HasFilter("{ix.filter_sql}")')
            chain.append(f'.HasDatabaseName("{ix.name}")')
            out.append(I2 + "".join(chain) + ";")
        for fk in t.fks:
            ref = entity_full(fk.ref_table)
            if len(fk.cols) == 1:
                key = f"e.{fk.cols[0]}"
            else:
                cols = ", ".join(f"e.{c}" for c in fk.cols)
                key = f"new {{ {cols} }}"
            behavior = "Cascade" if fk.on_delete == "CASCADE" else "Restrict"
            out.append(f"{I2}entity.HasOne<{ref}>().WithMany().HasForeignKey(e => {key}).OnDelete(DeleteBehavior.{behavior});")
        out.append(f"{I1}}});")
        out.append("")
    while out and out[-1] == "":
        out.pop()
    return "\n".join(out)


# ─────────────────────────────────────────────────────── file emitters ──────
def write(path, content):
    full = os.path.join(ROOT, path)
    os.makedirs(os.path.dirname(full), exist_ok=True)
    with open(full, "w", encoding="utf-8", newline="\n") as f:
        f.write(content if content.endswith("\n") else content + "\n")
    print(f"  wrote {path}")


def emit_entities(tables):
    for tname in sorted(tables):
        t = tables[tname]
        mod = TABLE_MODULE[tname]
        lines = [
            "// <auto-generated />",
            "#nullable enable",
            "",
            f"namespace Motorix.Modules.{mod}.Entities;",
            "",
            f"/// <summary>Table `{tname}` — mirrors docs/schema.sql (generated).</summary>",
            f"public class {tname}",
            "{",
        ]
        for c in t.columns:
            lines += emit_property(tname, c, "    ")
        lines.append("}")
        write(f"src/Modules/Motorix.Modules.{mod}/Entities/{tname}.cs", "\n".join(lines))


def emit_filters(tables):
    """Global query filters (01 §4 العزل) — TenantId من السياق فقط، لا من العميل."""
    lines = [
        "// <auto-generated />",
        "#nullable enable",
        "",
        "using Microsoft.EntityFrameworkCore;",
        "",
        "namespace Motorix.Infrastructure.Persistence;",
        "",
        "public partial class MotorixDbContext",
        "{",
        "    private void ConfigureTenantFilters(ModelBuilder modelBuilder)",
        "    {",
    ]
    for tname in sorted(tables):
        tbl = tables[tname]
        cols = {c.name: c for c in tbl.columns}
        full = entity_full(tname)
        if tname == "Tenants":
            expr = "_tenantId == null || x.Id == _tenantId"
        elif "TenantId" in cols:
            expr = "_tenantId == null || x.TenantId == _tenantId"
        else:
            continue
        lines.append(f"        modelBuilder.Entity<{full}>(entity => entity.HasQueryFilter(x => {expr}));")
    lines.append("    }")
    lines.append("}")
    write("src/Infrastructure/Motorix.Infrastructure/Persistence/MotorixDbContext.Filters.cs", "\n".join(lines))


def emit_context(tables, body):
    content = f"""// <auto-generated />
#nullable enable

using Microsoft.EntityFrameworkCore;
using Motorix.BuildingBlocks.Abstractions;

namespace Motorix.Infrastructure.Persistence;

/// <summary>Unit-of-work over the full Motorix schema (55 tables, docs/schema.sql).</summary>
public partial class MotorixDbContext : DbContext, IAppDbContext
{{
    private readonly long? _tenantId;

    public MotorixDbContext(DbContextOptions<MotorixDbContext> options, ITenantContext? tenantContext = null)
        : base(options)
    {{
        _tenantId = tenantContext?.TenantId;
    }}

    IQueryable<TEntity> IAppDbContext.Set<TEntity>() => Set<TEntity>();

    void IAppDbContext.Add<TEntity>(TEntity entity) => Set<TEntity>().Add(entity);

    void IAppDbContext.Remove<TEntity>(TEntity entity) => Set<TEntity>().Remove(entity);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {{
{body}

        ConfigureTenantFilters(modelBuilder);
    }}
}}
"""
    write("src/Infrastructure/Motorix.Infrastructure/Persistence/MotorixDbContext.cs", content)
    emit_filters(tables)


def emit_migration(tables, schema_sql, body):
    # Down(): drop FK constraints first (AccountingPeriods <-> FinancialDocuments
    # form an FK cycle), then all tables in reverse creation order.
    drop_lines = []
    for tname in tables:
        for fk in tables[tname].fks:
            drop_lines.append(f"        ALTER TABLE [{tname}] DROP CONSTRAINT [{fk.name}];")
    for tname in reversed(list(tables)):
        drop_lines.append(f"        DROP TABLE IF EXISTS [{tname}];")
    drops = "\n".join(drop_lines)
    sql_lines = ["        " + ln if ln else "" for ln in schema_sql.split("\n")]
    schema_literal = "\n".join(sql_lines)
    content = f"""// <auto-generated />
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Motorix.Infrastructure.Persistence.Migrations;

/// <summary>
/// Initial schema — the exact DDL from docs/schema.sql (55 tables). Phase 0.
/// </summary>
[DbContext(typeof(MotorixDbContext))]
[Migration("{MIGRATION_ID}")]
public partial class InitialCreate : Migration
{{
    private const string InitialSchemaSql = \"\"\"
{schema_literal}
        \"\"\";

    private const string InitialViewCashboxBalancesSql = \"\"\"
        CREATE VIEW dbo.v_CashboxBalances AS
        SELECT cb.TenantId, cb.Id AS CashboxId, cb.Name, cb.CurrencyCode,
               cb.CachedBalance, cb.MwaBookRate,
               COALESCE(SUM(CASE WHEN ce.Direction = 1 THEN ce.Amount ELSE 0 END), 0) AS TotalIn,
               COALESCE(SUM(CASE WHEN ce.Direction = 0 THEN ce.Amount ELSE 0 END), 0) AS TotalOut,
               COALESCE(SUM(CASE WHEN ce.Direction = 1 THEN ce.Amount ELSE -ce.Amount END), 0) AS Balance
        FROM dbo.Cashboxes cb
        LEFT JOIN dbo.CashboxEntries ce ON ce.CashboxId = cb.Id
        GROUP BY cb.TenantId, cb.Id, cb.Name, cb.CurrencyCode, cb.CachedBalance, cb.MwaBookRate;
        \"\"\";
    private const string InitialViewFxExposureSql = \"\"\"
        CREATE VIEW dbo.v_FxExposure AS
        SELECT b.TenantId, b.CurrencyCode,
               b.Balance AS CashboxBalance,
               COALESCE(REPLACE(STR(r.RateToFunctional, 30, 8), ' ', ''), '0') AS RateToFunctionalText
        FROM dbo.v_CashboxBalances b
        OUTER APPLY (
            SELECT TOP 1 r2.RateToFunctional
            FROM dbo.FxRates r2
            WHERE r2.TenantId = b.TenantId AND r2.CurrencyCode = b.CurrencyCode
            ORDER BY r2.EffectiveAt DESC
        ) r;
        \"\"\";

    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {{
        migrationBuilder.Sql(InitialSchemaSql);
        migrationBuilder.Sql(InitialViewCashboxBalancesSql);
        migrationBuilder.Sql(InitialViewFxExposureSql);
    }}

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {{
        migrationBuilder.Sql("DROP VIEW IF EXISTS dbo.v_FxExposure; DROP VIEW IF EXISTS dbo.v_CashboxBalances;");
        migrationBuilder.Sql(\"\"\"
{drops}
        \"\"\");
    }}

    /// <inheritdoc />
    protected override void BuildTargetModel(ModelBuilder modelBuilder)
    {{
{body}
    }}
}}
"""
    write(f"src/Infrastructure/Motorix.Infrastructure/Persistence/Migrations/{MIGRATION_ID}.cs", content)


def emit_snapshot(body):
    content = f"""// <auto-generated />
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Motorix.Infrastructure.Persistence.Migrations;

public partial class MotorixDbContextModelSnapshot : ModelSnapshot
{{
    /// <inheritdoc />
    protected override void BuildModel(ModelBuilder modelBuilder)
    {{
{body}
    }}
}}
"""
    write("src/Infrastructure/Motorix.Infrastructure/Persistence/Migrations/MotorixDbContextModelSnapshot.cs", content)


def emit_sln():
    projects = [
        ("Motorix.BuildingBlocks", r"src\BuildingBlocks\Motorix.BuildingBlocks\Motorix.BuildingBlocks.csproj"),
        ("Motorix.Infrastructure", r"src\Infrastructure\Motorix.Infrastructure\Motorix.Infrastructure.csproj"),
        ("Motorix.Modules.Identity", r"src\Modules\Motorix.Modules.Identity\Motorix.Modules.Identity.csproj"),
        ("Motorix.Modules.Dealer", r"src\Modules\Motorix.Modules.Dealer\Motorix.Modules.Dealer.csproj"),
        ("Motorix.Modules.Finance", r"src\Modules\Motorix.Modules.Finance\Motorix.Modules.Finance.csproj"),
        ("Motorix.Modules.Marketplace", r"src\Modules\Motorix.Modules.Marketplace\Motorix.Modules.Marketplace.csproj"),
        ("Motorix.Modules.Platform", r"src\Modules\Motorix.Modules.Platform\Motorix.Modules.Platform.csproj"),
        ("Motorix.Web", r"src\Web\Motorix.Web\Motorix.Web.csproj"),
        ("Motorix.Tests", r"tests\Motorix.Tests\Motorix.Tests.csproj"),
    ]
    kind = "{FAE04EC0-301F-11D3-BF4B-00C04F79EFBC}"
    lines = [
        "Microsoft Visual Studio Solution File, Format Version 12.00",
        "# Visual Studio Version 17",
    ]
    guids = {}
    for idx, (name, path) in enumerate(projects):
        guid = "{%08X-0000-4000-8000-%012X}" % (0x1000 + idx, 0xABC000 + idx)
        guids[name] = guid
        lines.append(f'Project("{kind}") = "{name}", "{path}", "{guid}"')
        lines.append("EndProject")
    lines.append("Global")
    lines.append("\tGlobalSection(SolutionConfigurationPlatforms) = preSolution")
    lines.append("\t\tDebug|Any CPU = Debug|Any CPU")
    lines.append("\t\tRelease|Any CPU = Release|Any CPU")
    lines.append("\tEndGlobalSection")
    lines.append("\tGlobalSection(ProjectConfigurationPlatforms) = postSolution")
    for name, _ in projects:
        g = guids[name]
        for cfg in ("Debug", "Release"):
            lines.append(f"\t\t{g}.{cfg}|Any CPU.ActiveCfg = {cfg}|Any CPU")
            lines.append(f"\t\t{g}.{cfg}|Any CPU.Build.0 = {cfg}|Any CPU")
    lines.append("\tEndGlobalSection")
    lines.append("EndGlobal")
    write("Motorix.sln", "\n".join(lines) + "\n")


CSPROJ = """<Project Sdk="{sdk}">

  <PropertyGroup>
    <!-- TargetFramework/Nullable/ImplicitUsings تأتي من Directory.Build.props (مصدر واحد) -->
    <RootNamespace>{ns}</RootNamespace>
    <AssemblyName>{ns}</AssemblyName>
  </PropertyGroup>

{refs}</Project>
"""


def proj_refs(items):
    if not items:
        return ""
    out = ["  <ItemGroup>\n"]
    for it in items:
        out.append(f"    {it}\n")
    out.append("  </ItemGroup>\n\n")
    return "".join(out)


def emit_csprojs():
    p = lambda n: f'<ProjectReference Include="..\\..\\..\\{n}" />'
    write("src/BuildingBlocks/Motorix.BuildingBlocks/Motorix.BuildingBlocks.csproj",
          CSPROJ.format(sdk="Microsoft.NET.Sdk", ns="Motorix.BuildingBlocks", refs=proj_refs([
              '<FrameworkReference Include="Microsoft.AspNetCore.App" />',
          ])))
    mod_ref = proj_refs(['<ProjectReference Include="..\\..\\BuildingBlocks\\Motorix.BuildingBlocks\\Motorix.BuildingBlocks.csproj" />']) + proj_refs([
        '<FrameworkReference Include="Microsoft.AspNetCore.App" />',
    ])
    mod_extra = {
        "Motorix.Modules.Identity": [
            '<PackageReference Include="BCrypt.Net-Next" />',
            '<PackageReference Include="System.IdentityModel.Tokens.Jwt" />',
        ],
    }
    for mod in ("Identity", "Dealer", "Finance", "Marketplace", "Platform"):
        extra = mod_extra.get(f"Motorix.Modules.{mod}", [])
        refs = mod_ref + (proj_refs(extra) if extra else "")
        write(f"src/Modules/Motorix.Modules.{mod}/Motorix.Modules.{mod}.csproj",
              CSPROJ.format(sdk="Microsoft.NET.Sdk", ns=f"Motorix.Modules.{mod}", refs=refs))
    infra_refs = proj_refs([
        '<ProjectReference Include="..\\..\\BuildingBlocks\\Motorix.BuildingBlocks\\Motorix.BuildingBlocks.csproj" />',
        '<ProjectReference Include="..\\..\\Modules\\Motorix.Modules.Identity\\Motorix.Modules.Identity.csproj" />',
        '<ProjectReference Include="..\\..\\Modules\\Motorix.Modules.Dealer\\Motorix.Modules.Dealer.csproj" />',
        '<ProjectReference Include="..\\..\\Modules\\Motorix.Modules.Finance\\Motorix.Modules.Finance.csproj" />',
        '<ProjectReference Include="..\\..\\Modules\\Motorix.Modules.Marketplace\\Motorix.Modules.Marketplace.csproj" />',
        '<ProjectReference Include="..\\..\\Modules\\Motorix.Modules.Platform\\Motorix.Modules.Platform.csproj" />',
    ]) + proj_refs([
        '<PackageReference Include="Microsoft.EntityFrameworkCore.SqlServer" />',
        '<PackageReference Include="Microsoft.EntityFrameworkCore.Design" PrivateAssets="all" />',
        '<PackageReference Include="Microsoft.Extensions.DependencyInjection.Abstractions" />',
    ])
    write("src/Infrastructure/Motorix.Infrastructure/Motorix.Infrastructure.csproj",
          CSPROJ.format(sdk="Microsoft.NET.Sdk", ns="Motorix.Infrastructure", refs=infra_refs))
    web_refs = proj_refs([
        '<ProjectReference Include="..\\..\\Infrastructure\\Motorix.Infrastructure\\Motorix.Infrastructure.csproj" />',
        '<ProjectReference Include="..\\..\\BuildingBlocks\\Motorix.BuildingBlocks\\Motorix.BuildingBlocks.csproj" />',
    ]) + proj_refs([
        '<PackageReference Include="Microsoft.AspNetCore.Authentication.JwtBearer" />',
    ])
    web = CSPROJ.format(sdk="Microsoft.NET.Sdk.Web", ns="Motorix.Web", refs=web_refs)
    write("src/Web/Motorix.Web/Motorix.Web.csproj", web)
    test_refs = proj_refs([
        '<ProjectReference Include="..\\..\\src\\BuildingBlocks\\Motorix.BuildingBlocks\\Motorix.BuildingBlocks.csproj" />',
        '<ProjectReference Include="..\\..\\src\\Infrastructure\\Motorix.Infrastructure\\Motorix.Infrastructure.csproj" />',
    ]) + proj_refs([
        '<PackageReference Include="Microsoft.EntityFrameworkCore.InMemory" />',
        '<PackageReference Include="Microsoft.NET.Test.Sdk" />',
        '<PackageReference Include="xunit" />',
        '<PackageReference Include="xunit.runner.visualstudio" />',
    ])
    write("tests/Motorix.Tests/Motorix.Tests.csproj",
          CSPROJ.format(sdk="Microsoft.NET.Sdk", ns="Motorix.Tests", refs=test_refs))


# ──────────────────────────────────────────────────────────── checks ────────
def run_checks(tables, indexes):
    if len(tables) != 55:
        die(f"expected 55 tables, parsed {len(tables)}")
    missing = set(TABLE_MODULE) and set(tables) - set(TABLE_MODULE)
    if missing:
        die(f"tables without module mapping: {sorted(missing)}")
    extra = set(TABLE_MODULE) - set(tables)
    if extra:
        die(f"module map lists unknown tables: {sorted(extra)}")
    for t in tables.values():
        for fk in t.fks:
            if fk.ref_table not in tables:
                die(f"{t.name}: FK target {fk.ref_table} missing")
            ref = tables[fk.ref_table]
            if sorted(fk.ref_cols) != sorted(ref.pk_cols) and set(fk.ref_cols) - {c.name for c in ref.columns}:
                die(f"{t.name}: FK cols not found on {fk.ref_table}")
        cols = [c.name for c in t.columns]
        if len(cols) != len(set(cols)):
            die(f"{t.name}: duplicate column")
        for c in t.columns:
            if c.base == "DECIMAL" and not (c.size and c.scale is not None):
                die(f"{t.name}.{c.name}: decimal without precision")
    # cross-check FK cols exist locally
    for t in tables.values():
        local = {c.name for c in t.columns}
        for fk in t.fks:
            for c in fk.cols:
                if c not in local:
                    die(f"{t.name}: FK column {c} missing locally")
    print(f"  checks OK — {len(tables)} tables, {len(indexes)} indexes, "
          f"{sum(len(t.fks) for t in tables.values())} FKs")


# ─────────────────────────────────────────────────────────────── main ───────
def main():
    print(f"parsing {os.path.relpath(SCHEMA, ROOT)} ...")
    tables, indexes = parse_schema(SCHEMA)
    run_checks(tables, indexes)
    body = emit_fluent_body_v2(tables)
    with open(SCHEMA, encoding="utf-8") as f:
        schema_sql = f.read().rstrip("\n")
    emit_entities(tables)
    emit_context(tables, body)
    emit_migration(tables, schema_sql, body)
    emit_snapshot(body)
    emit_sln()
    emit_csprojs()
    print("done.")


if __name__ == "__main__":
    main()
