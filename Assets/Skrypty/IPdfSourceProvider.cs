using UnityEngine;

public interface IPdfSourceProvider
{
    void Init(string pdfRoot);
    PdfMeta LoadMeta(string sourcePathOrId);
    UnityEngine.Sprite RenderPage(string sourcePathOrId, int page, float scale = 1f);
}
public struct PdfMeta
{
    public string title; public int pageCount;
    public PdfMeta(string t, int c) { title = t; pageCount = c; }
}
