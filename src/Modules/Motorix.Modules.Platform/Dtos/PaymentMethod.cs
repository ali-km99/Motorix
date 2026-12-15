namespace Motorix.Modules.Platform.Dtos;

/// <summary>طرق دفع الاشتراك (docs/01 §3.6): نقد/تحويل/سداد/تجارو/تجارو باي/موبي مال/إدفع لي.</summary>
public static class PaymentMethod
{
    public const int Cash = 0;

    public const int BankTransfer = 1;

    public const int Sadad = 2;

    public const int Tadawul = 3;

    public const int TadawulPay = 4;

    public const int Mobimal = 5;

    public const int EdfaLy = 6;

    public static bool IsValid(int method) => method is >= Cash and <= EdfaLy;
}
