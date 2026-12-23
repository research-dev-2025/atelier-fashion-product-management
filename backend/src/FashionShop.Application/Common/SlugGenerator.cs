using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace FashionShop.Application.Common;

public static partial class SlugGenerator
{
    public static string Generate(string input)
    {
        if (string.IsNullOrWhiteSpace(input))
            return Guid.NewGuid().ToString("N")[..8];

        var normalized = input.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(normalized.Length);

        foreach (var c in normalized)
        {
            var category = CharUnicodeInfo.GetUnicodeCategory(c);
            if (category == UnicodeCategory.NonSpacingMark)
                continue;

            sb.Append(c switch
            {
                'đ' => 'd',
                _ => c
            });
        }

        var cleaned = NonAlphanumericRegex().Replace(sb.ToString().Normalize(NormalizationForm.FormC), "-");
        cleaned = MultiHyphenRegex().Replace(cleaned, "-").Trim('-');
        return string.IsNullOrWhiteSpace(cleaned) ? Guid.NewGuid().ToString("N")[..8] : cleaned;
    }

    [GeneratedRegex("[^a-z0-9]+")]
    private static partial Regex NonAlphanumericRegex();

    [GeneratedRegex("-{2,}")]
    private static partial Regex MultiHyphenRegex();
}
