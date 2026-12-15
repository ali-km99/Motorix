using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Motorix.Infrastructure.Persistence;
using Motorix.Modules.Dealer.Entities;
using Motorix.Modules.Finance.Entities;
using Motorix.Modules.Identity.Entities;

namespace Motorix.Tests;

/// <summary>
/// اتساق التصميم ↔ الكود: نموذج EF يجب أن يطابق docs/schema.sql (56 جدولاً)
/// وأن تحترم أعمدة الدقة المالية قواعد 07 §10.
/// </summary>
public class ModelParityTests
{
    private static MotorixDbContext ModelOnlyDb()
    {
        var options = new DbContextOptionsBuilder<MotorixDbContext>()
            .UseSqlServer("Server=none;Database=ModelOnly;TrustServerCertificate=True;Encrypt=False")
            .Options;
        return new MotorixDbContext(options);
    }

    private static string FindSchemaPath()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "docs", "schema.sql");
            if (File.Exists(candidate))
            {
                return candidate;
            }

            dir = dir.Parent!;
        }

        throw new FileNotFoundException("docs/schema.sql not found above test base directory");
    }

    [Fact]
    public void Model_TablesMatchSchemaSql_56Tables()
    {
        using var db = ModelOnlyDb();
        var modelTables = db.Model.GetEntityTypes()
            .Select(e => e.GetTableName()!)
            .Where(n => n is not null)
            .Distinct()
            .OrderBy(n => n, StringComparer.Ordinal)
            .ToList();

        var schemaTables = Regex.Matches(File.ReadAllText(FindSchemaPath()), @"CREATE TABLE (\w+)")
            .Select(m => m.Groups[1].Value)
            .Distinct()
            .OrderBy(n => n, StringComparer.Ordinal)
            .ToList();

        Assert.Equal(56, modelTables.Count);
        Assert.Equal(schemaTables, modelTables);
    }

    [Fact]
    public void FinancialColumns_FollowPrecisionRules()
    {
        using var db = ModelOnlyDb();

        var fd = db.Model.FindEntityType(typeof(FinancialDocuments))!;

        var original = fd.FindProperty(nameof(FinancialDocuments.OriginalAmount))!;
        Assert.Equal(19, original.GetPrecision());
        Assert.Equal(4, original.GetScale());

        var rate = fd.FindProperty(nameof(FinancialDocuments.RecognitionRate))!;
        Assert.Equal(19, rate.GetPrecision());
        Assert.Equal(8, rate.GetScale());

        var line = db.Model.FindEntityType(typeof(JournalLines))!;
        var debit = line.FindProperty(nameof(JournalLines.Debit))!;
        Assert.Equal(19, debit.GetPrecision());
        Assert.Equal(4, debit.GetScale());
    }

    [Fact]
    public void RowVersion_IsRowVersion_IdentityAndGeneratedKeys()
    {
        using var db = ModelOnlyDb();

        var fd = db.Model.FindEntityType(typeof(FinancialDocuments))!;
        var rowVersion = fd.FindProperty(nameof(FinancialDocuments.RowVersion))!;
        Assert.Equal("rowversion", rowVersion.GetColumnType());
        Assert.True(rowVersion.IsConcurrencyToken);

        var users = db.Model.FindEntityType(typeof(Users))!;
        Assert.Equal(ValueGenerated.OnAdd, users.FindProperty(nameof(Users.Id))!.ValueGenerated);

        var statuses = db.Model.FindEntityType(typeof(CarStatuses))!;
        Assert.Equal(ValueGenerated.Never, statuses.FindProperty(nameof(CarStatuses.Id))!.ValueGenerated);

        var currencies = db.Model.FindEntityType(typeof(Currencies))!;
        Assert.Equal(ValueGenerated.Never, currencies.FindProperty(nameof(Currencies.Code))!.ValueGenerated);
    }

    [Fact]
    public void FilteredUniqueIndexes_AreConfigured()
    {
        using var db = ModelOnlyDb();

        var fd = db.Model.FindEntityType(typeof(FinancialDocuments))!;
        Assert.Contains(fd.GetIndexes(), i => i.GetFilter() is not null && i.IsUnique);

        var users = db.Model.FindEntityType(typeof(Users))!;
        Assert.Contains(users.GetIndexes(), i => i.GetFilter() is not null);
    }
}
