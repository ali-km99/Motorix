using Motorix.BuildingBlocks.Constants;

namespace Motorix.Modules.Finance.Documents;

/// <summary>صيغة ترقيم المستندات: بادئة النوع + رقم تسلسلي (02 §10).</summary>
public static class DocNumbers
{
    public static string Format(DocType docType, long number)
    {
        var prefix = docType switch
        {
            DocType.Transfer => "TR",
            DocType.OpeningBalance => "OB",
            DocType.ManualJournal => "MJ",
            DocType.Payment => "PM",
            DocType.PurchaseInvoice => "PI",
            DocType.CostDocument => "CD",
            DocType.MaintenanceOrder => "MO",
            DocType.Expense => "EX",
            DocType.Sale => "SL",
            DocType.ExchangeDeal => "XD",
            DocType.AllocationAdjustment => "AA",
            DocType.CogsAdjustment => "CA",
            DocType.Revaluation => "RV",
            DocType.Loan => "LN",
            _ => "DOC",
        };
        return prefix + "-" + number.ToString("000000");
    }
}
