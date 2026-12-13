namespace Motorix.BuildingBlocks.Constants;

/// <summary>دورة حياة المستند (07 §6.1).</summary>
public enum DocumentStatus
{
    Draft = 0,
    Posted = 1,
    Reversed = 2,
    Replaced = 3,
}

/// <summary>حالة الفترة المحاسبية (OD-2/OD-3).</summary>
public enum AccountingPeriodStatus
{
    Open = 0,
    Closed = 1,
}
