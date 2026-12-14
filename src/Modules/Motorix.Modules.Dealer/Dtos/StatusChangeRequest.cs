namespace Motorix.Modules.Dealer.Dtos;

/// <summary>انتقال حالة الإعلان (0 مسودة، 1 منشور، 2 متوقف، 3 مباع، 4 مؤرشف).</summary>
public sealed record StatusChangeRequest(int ListingStatus);
