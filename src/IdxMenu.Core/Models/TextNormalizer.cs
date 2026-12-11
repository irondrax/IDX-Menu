using System.Globalization;
using System.Text;

namespace IdxMenu.Core.Models;

/// <summary>Normalizes text for case and accent insensitive matching ("Größe" ~ "grosse").</summary>
public static class TextNormalizer
{
    public static string RemoveDiacritics(string text)
    {
        if (string.IsNullOrEmpty(text)) return text;
        var sb = new StringBuilder(text.Length + 4);
        foreach (var ch in text)
        {
            switch (ch)
            {
                case 'ß': sb.Append("ss"); continue;
                case 'ẞ': sb.Append("SS"); continue;
                case 'æ': sb.Append("ae"); continue;
                case 'Æ': sb.Append("AE"); continue;
                case 'ø': sb.Append('o'); continue;
                case 'Ø': sb.Append('O'); continue;
            }

            if (ch < 128) { sb.Append(ch); continue; }

            var decomposed = ch.ToString().Normalize(NormalizationForm.FormD);
            foreach (var d in decomposed)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(d) != UnicodeCategory.NonSpacingMark)
                    sb.Append(d);
            }
        }
        return sb.ToString();
    }

    /// <summary>Lower case, accent free version of <paramref name="text"/>.</summary>
    public static string Normalize(string text) => RemoveDiacritics(text).ToLowerInvariant();
}
