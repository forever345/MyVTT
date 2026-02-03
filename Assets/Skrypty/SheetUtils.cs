using System.Linq;
using UnityEngine;

public static class SheetUtils
{
    public static Sprite[] GetPages(Sprite[] explicitPages, string folderOrNull)
    {
        if (explicitPages != null && explicitPages.Length > 0)
            return explicitPages.Where(s => s).ToArray();

        if (!string.IsNullOrWhiteSpace(folderOrNull))
        {
            var arr = Resources.LoadAll<Sprite>(folderOrNull);
            if (arr != null && arr.Length > 0)
            {
                // sortowanie po nazwie (prosto)
                return arr.OrderBy(s => s.name, System.StringComparer.OrdinalIgnoreCase).ToArray();
            }
        }
        return System.Array.Empty<Sprite>();
    }
}