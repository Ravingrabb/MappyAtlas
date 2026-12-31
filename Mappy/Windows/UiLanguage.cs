using System.Linq;
using Lumina.Excel.Sheets;

namespace Mappy.Windows;

internal static class UiLanguage
{
    // Match translated game data even when the launcher language is English.
    internal static bool Russian => Service.DataManager.GetExcelSheet<Map>()
        .GetRow(89).PlaceName.Value.Name.ExtractText().Any(c => c >= 0x0400 && c <= 0x04ff);
}
