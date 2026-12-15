namespace Motorix.Modules.Marketplace.Dtos;

/// <summary>أسباب البلاغات (docs/01 §3.5): احتيال/سعر وهمي/مباعة/مواصفات خاطئة/محتوى مسيء.</summary>
public static class ReportReason
{
    public const int Fraud = 0;

    public const int FakePrice = 1;

    public const int AlreadySold = 2;

    public const int WrongSpecs = 3;

    public const int OffensiveContent = 4;

    public static bool IsValid(int reason) => reason is Fraud or FakePrice or AlreadySold or WrongSpecs or OffensiveContent;
}
