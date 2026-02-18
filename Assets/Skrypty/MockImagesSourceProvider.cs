using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI; // tylko dla Sprite.Create (OK)

public class MockImagesSourceProvider : MonoBehaviour, IPdfSourceProvider
{
    [Tooltip("Katalog bazowy z podręcznikami / obrazami stron.")]
    [SerializeField] private string pdfRoot = "";


    // Obsługiwane rozszerzenia plików stron
    private static readonly string[] EXTS = { ".png", ".jpg", ".jpeg" };

    // Cache listy plików / metadanych per źródło
    private readonly Dictionary<string, List<string>> _sourcePages = new();
    private readonly Dictionary<string, PdfMeta> _sourceMeta = new(); 

    public void Init(string root)
    {
        if (!string.IsNullOrEmpty(root)) pdfRoot = root;
        if (string.IsNullOrEmpty(pdfRoot)) pdfRoot = ".";
    }

    public PdfMeta LoadMeta(string sourcePathOrId)
    {
        var abs = ResolvePath(sourcePathOrId, out bool isPdfFile);

        // Jeśli podano PDF → szukamy folderu z obrazami o nazwie "<nazwa>_pages"
        // Jeśli podano folder → używamy go bezpośrednio.
        string pagesDir = abs;
        if (isPdfFile)
        {
            var fileNameNoExt = Path.GetFileNameWithoutExtension(abs);
            var dirOfPdf = Path.GetDirectoryName(abs) ?? pdfRoot;
            pagesDir = Path.Combine(dirOfPdf, fileNameNoExt + "_pages");
        }

        if (!Directory.Exists(pagesDir))
            throw new FileNotFoundException($"Brak folderu z obrazami stron: {pagesDir}");

        var files = Directory
            .EnumerateFiles(pagesDir)
            .Where(p => EXTS.Contains(Path.GetExtension(p).ToLowerInvariant()))
            .OrderBy(NaturalKey)       // porządek 1,2,3…10
            .ToList();

        if (files.Count == 0)
            throw new InvalidOperationException($"Nie znaleziono obrazów stron w: {pagesDir}");

        _sourcePages[abs] = files;

        var title = isPdfFile
            ? Path.GetFileNameWithoutExtension(abs)
            : new DirectoryInfo(pagesDir).Name;

        var meta = new PdfMeta(title, files.Count);
        _sourceMeta[abs] = meta;
        return meta;
    }

    public Sprite RenderPage(string sourcePathOrId, int page, float scale = 1f)
    {
        var abs = ResolvePath(sourcePathOrId, out bool isPdfFile);

        if (!_sourcePages.TryGetValue(abs, out var files))
        {
            // jeśli ktoś wywoła Render bez LoadMeta – spróbujmy dograć meta
            LoadMeta(sourcePathOrId);
            files = _sourcePages[abs];
        }

        if (page < 1 || page > files.Count) return null;

        var file = files[page - 1];
        var data = File.ReadAllBytes(file);

        // Wczytaj teksturę i utwórz Sprite
        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        if (!tex.LoadImage(data, markNonReadable: false))
        {
            UnityEngine.Object.Destroy(tex);
            return null;
        }

        // PixelsPerUnit = 100 (standard UI)
        var sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
        sprite.name = $"{Path.GetFileNameWithoutExtension(file)}";
        return sprite;
    }

    // --- Helpers ------------------------------------------------------------

    private string ResolvePath(string sourcePathOrId, out bool isPdfFile)
    {
        // Gdy podano ścieżkę względną → dołącz do pdfRoot
        string abs = Path.IsPathRooted(sourcePathOrId)
            ? sourcePathOrId
            : Path.Combine(pdfRoot, sourcePathOrId);

        isPdfFile = string.Equals(Path.GetExtension(abs), ".pdf", StringComparison.OrdinalIgnoreCase);

        // Jeśli to PDF, a nie istnieje (na MVP to OK — użyjemy <name>_pages)
        // Jeśli to folder, musi istnieć
        if (!isPdfFile && !Directory.Exists(abs))
            throw new FileNotFoundException($"Nie znaleziono folderu: {abs}");

        return abs;
    }

    // Natural sort klucza: wydobywa liczby z nazwy pliku, aby 2 < 10
    private static (string alpha, int num) NaturalKey(string path)
    {
        var name = Path.GetFileNameWithoutExtension(path);
        int i = name.Length - 1;
        while (i >= 0 && char.IsDigit(name[i])) i--;
        var alpha = name.Substring(0, i + 1);
        var numStr = name.Substring(i + 1);
        int num = 0;
        int.TryParse(numStr, out num);
        return (alpha, num);
    }
}
