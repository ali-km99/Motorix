using System.Text;

namespace Motorix.BuildingBlocks.Text;

/// <summary>
/// تطبيع النص العربي للبحث في السوق العام (docs/01 §3.4):
/// إزالة التشكيل، أإآٱ←ا، ة←ه، ى←ي، حروف لاتينية صغيرة، وضغط المسافات.
/// </summary>
public static class ArabicTextNormalizer
{
    public static string Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var builder = new StringBuilder(value.Length);
        foreach (var ch in value)
        {
            if (ch is '\u064B' or '\u064C' or '\u064D' or '\u064E' or '\u064F' or '\u0650' or '\u0651' or '\u0652')
            {
                continue; // تشكيل
            }

            if (char.IsWhiteSpace(ch))
            {
                if (builder.Length > 0 && builder[^1] != ' ')
                {
                    builder.Append(' ');
                }

                continue;
            }

            builder.Append(ch switch
            {
                '\u0622' or '\u0623' or '\u0625' or '\u0671' => '\u0627',
                '\u0629' => '\u0647',
                '\u0649' => '\u064A',
                _ => char.ToLowerInvariant(ch),
            });
        }

        if (builder.Length > 0 && builder[^1] == ' ')
        {
            builder.Length -= 1;
        }

        return builder.ToString();
    }
}
