using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;

/// <summary>
/// PdfiumSourceProvider - wrapper dla pdfium.dll oparty na dynamicznym ³adowaniu i delegatach.
/// Implementuje IPdfSourceProvider (Init, LoadMeta, RenderPage).
/// Wymaga: Assets/Plugins/x86_64/pdfium.dll (Windows x64).
/// </summary>
public class PdfiumSourceProvider : MonoBehaviour, IPdfSourceProvider
{
    // optional page width/height delegates (take page handle, return double points)
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate double DFPDF_GetPageWidthF(IntPtr page);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate double DFPDF_GetPageHeightF(IntPtr page);

    // pola (dynamic delegates)
    private DFPDF_GetPageWidthF p_FPDF_GetPageWidthF;
    private DFPDF_GetPageHeightF p_FPDF_GetPageHeightF;

    [Tooltip("Skalowanie DPI dla renderu (72dpi = 1x). 150–200 = dobra jakoœæ.")]
    [Range(72, 300)] public int dpi = 160;

    private string _root = ".";
    private readonly Dictionary<string, DocHandle> _docs = new();

    // Native handle
    private IntPtr _pdfiumHandle = IntPtr.Zero;

    #region kernel32 imports
    [DllImport("kernel32", SetLastError = true, CharSet = CharSet.Auto)]
    private static extern IntPtr LoadLibrary(string lpFileName);
    [DllImport("kernel32", SetLastError = true)]
    private static extern bool FreeLibrary(IntPtr hModule);
    [DllImport("kernel32", SetLastError = true, CharSet = CharSet.Ansi)]
    private static extern IntPtr GetProcAddress(IntPtr hModule, string procName);
    #endregion

    #region delegates (FPDF)
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void DFPDF_InitLibrary();
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void DFPDF_DestroyLibrary();
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate IntPtr DFPDF_LoadDocument([MarshalAs(UnmanagedType.LPStr)] string file_path, [MarshalAs(UnmanagedType.LPStr)] string password);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void DFPDF_CloseDocument(IntPtr document);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int DFPDF_GetPageCount(IntPtr document);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate IntPtr DFPDF_LoadPage(IntPtr document, int page_index);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void DFPDF_ClosePage(IntPtr page);

    // IMPORTANT: use double for out width/height (PDFium 'F' functions commonly use double precision)
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int DFPDF_GetPageSizeByIndexF(IntPtr document, int page_index, out double width, out double height);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate IntPtr DFPDFBitmap_Create(int width, int height, int alpha);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void DFPDFBitmap_Destroy(IntPtr bitmap);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate IntPtr DFPDFBitmap_GetBuffer(IntPtr bitmap);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int DFPDFBitmap_GetStride(IntPtr bitmap);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void DFPDFBitmap_FillRect(IntPtr bitmap, int left, int top, int width, int height, uint color);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void DFPDF_RenderPageBitmap(IntPtr bitmap, IntPtr page, int start_x, int start_y, int size_x, int size_y, int rotate, int flags);
    #endregion

    #region delegate instances
    private DFPDF_InitLibrary p_FPDF_InitLibrary;
    private DFPDF_DestroyLibrary p_FPDF_DestroyLibrary;
    private DFPDF_LoadDocument p_FPDF_LoadDocument;
    private DFPDF_CloseDocument p_FPDF_CloseDocument;
    private DFPDF_GetPageCount p_FPDF_GetPageCount;
    private DFPDF_LoadPage p_FPDF_LoadPage;
    private DFPDF_ClosePage p_FPDF_ClosePage;
    private DFPDF_GetPageSizeByIndexF p_FPDF_GetPageSizeByIndexF;

    private DFPDFBitmap_Create p_FPDFBitmap_Create;
    private DFPDFBitmap_Destroy p_FPDFBitmap_Destroy;
    private DFPDFBitmap_GetBuffer p_FPDFBitmap_GetBuffer;
    private DFPDFBitmap_GetStride p_FPDFBitmap_GetStride;
    private DFPDFBitmap_FillRect p_FPDFBitmap_FillRect;
    private DFPDF_RenderPageBitmap p_FPDF_RenderPageBitmap;
    #endregion

    // Doc handle
    private struct DocHandle { public IntPtr doc; public int pageCount; }

    // ==== IPdfSourceProvider ====
    public void Init(string pdfRoot)
    {
        _root = string.IsNullOrEmpty(pdfRoot) ? "." : pdfRoot;

        string dllPath = Path.Combine(Application.dataPath, "Plugins", "x86_64", "pdfium.dll");
        Debug.Log($"[PDFium] Init: trying DLL at {dllPath} (exists? {File.Exists(dllPath)})");

        if (!LoadPdfiumNative(dllPath))
        {
            Debug.LogError("[PDFium] Native load failed - cannot use Pdfium provider.");
            return;
        }

        // init library
        try
        {
            Native_FPDF_InitLibrary();
            Debug.Log("[PDFium] FPDF_InitLibrary ok");
        }
        catch (Exception ex)
        {
            Debug.LogError("[PDFium] Init failed: " + ex);
        }

        // tymczasowy test na stronie 0 (pierwszej)
        //TestPageSizeSignatures(Path.Combine(Application.dataPath, "Resources", "CompendiumResources", "WFRP2ed", "WFRP2ed.pdf"), 0);
    }

    public PdfMeta LoadMeta(string sourcePathOrId)
    {
        var abs = ResolveAbsPath(sourcePathOrId);
        var doc = GetOrOpen(abs);
        var title = Path.GetFileNameWithoutExtension(abs);
        return new PdfMeta(title, doc.pageCount);
    }

    public Sprite RenderPage(string sourcePathOrId, int page, float scale = 1f)
    {
        // resolve & quick checks
        var abs = ResolveAbsPath(sourcePathOrId);
        Debug.Log($"[PDFium-Debug] RenderPage: absPath='{abs}', file exists? {File.Exists(abs)}");

        var doc = GetOrOpen(abs); // GetOrOpen logs errors if fail
        if (doc.doc == IntPtr.Zero)
        {
            Debug.LogError("[PDFium-Debug] RenderPage: doc handle is zero");
            return null;
        }

        if (doc.pageCount <= 0)
        {
            Debug.LogWarning("[PDFium-Debug] RenderPage: pageCount <= 0");
            return null;
        }

        page = Mathf.Clamp(page, 1, doc.pageCount);

        // 1) spróbuj GetPageSizeByIndexF (out double -> cast to float)
        Debug.Log($"[PDFium-Debug] Using docPtr={doc.doc}, pageCount={doc.pageCount}");
        int got = Native_FPDF_GetPageSizeByIndexF(doc.doc, page - 1, out double wPtD, out double hPtD);

        // --- DETAILED DEBUGGING LOGS (raw double, bits, cast, math) ---
        Debug.Log($"[PDFium-DBG-RAW] native double -> wPtD={wPtD}, hPtD={hPtD}");
        if (double.IsNaN(wPtD) || double.IsNaN(hPtD)) Debug.LogWarning("[PDFium-DBG] native returned NaN");
        if (double.IsInfinity(wPtD) || double.IsInfinity(hPtD)) Debug.LogWarning("[PDFium-DBG] native returned Infinity");

        // bitowa reprezentacja (przydatne przy mismatchie sygnatur)
        long wBits = BitConverter.DoubleToInt64Bits(wPtD);
        long hBits = BitConverter.DoubleToInt64Bits(hPtD);
        Debug.Log($"[PDFium-DBG-BITS] double bits -> wBits=0x{wBits:X}, hBits=0x{hBits:X}");

        // rzutowanie
        float wPt = (float)wPtD;
        float hPt = (float)hPtD;
        Debug.Log($"[PDFium-DBG-CAST] after cast -> wPt=(float){wPt}, hPt=(float){hPt}");

        // obliczenia pikselowe (ale jeszcze ich nie u¿ywamy; tylko logujemy)
        float pxWf_check = wPt / 72f * dpi * scale;
        float pxHf_check = hPt / 72f * dpi * scale;
        Debug.Log($"[PDFium-DBG-MATH] preview pxWf={pxWf_check}, pxHf={pxHf_check} (dpi={dpi}, scale={scale})");

        Debug.Log($"[PDFium-Debug] GetPageSizeByIndexF -> {got}; widthPts={wPtD}, heightPts={hPtD}");


        // 2) fallback: jeœli niepoprawne w/h - u¿yj page handle + FPDF_GetPageWidthF/HeightF (jeœli jest)
        if (got == 0 || hPt <= 0f)
        {
            Debug.LogWarning("[PDFium-Debug] GetPageSizeByIndexF failed or returned zero height. Falling back to page-handle width/height.");
            IntPtr pageForSize = Native_FPDF_LoadPage(doc.doc, page - 1);
            if (pageForSize == IntPtr.Zero)
            {
                Debug.LogError($"[PDFium-Debug] FPDF_LoadPage failed for page {page}");
                return null;
            }

            try
            {
                bool usedAlt = false;
                if (p_FPDF_GetPageWidthF != null && p_FPDF_GetPageHeightF != null)
                {
                    try
                    {
                        double wD = p_FPDF_GetPageWidthF(pageForSize);
                        double hD = p_FPDF_GetPageHeightF(pageForSize);
                        wPt = (float)wD;
                        hPt = (float)hD;
                        Debug.Log($"[PDFium-Debug] FPDF_GetPageWidthF/HeightF -> widthPts={wPt}, heightPts={hPt}");
                        usedAlt = true;
                    }
                    catch (Exception ex)
                    {
                        Debug.LogWarning("[PDFium-Debug] calling p_FPDF_GetPageWidthF/HeightF threw: " + ex);
                    }
                }
                else
                {
                    Debug.LogWarning("[PDFium-Debug] p_FPDF_GetPageWidthF/p_FPDF_GetPageHeightF not bound; cannot use page-handle fallback.");
                }

                if (!usedAlt)
                {
                    int got2 = Native_FPDF_GetPageSizeByIndexF(doc.doc, page - 1, out double w2D, out double h2D);
                    float w2 = (float)w2D;
                    float h2 = (float)h2D;
                    Debug.Log($"[PDFium-Debug] Retry GetPageSizeByIndexF -> {got2}; w2={w2D}, h2={h2D}");
                    if (got2 != 0 && h2 > 0f)
                    {
                        wPt = w2; hPt = h2;
                    }
                    else
                    {
                        Debug.LogError("[PDFium-Debug] Unable to determine page dimensions (both methods failed).");
                        return null;
                    }
                }
            }
            finally
            {
                Native_FPDF_ClosePage(pageForSize);
            }
        }

        // security check on dimensions
        if (wPt <= 0f || hPt <= 0f)
        {
            Debug.LogError($"[PDFium-Debug] Invalid page dimensions: wPt={wPt}, hPt={hPt}");
            return null;
        }

        // compute pixels from points (1 point = 1/72 inch)
        float pxWf = wPt / 72f * dpi * scale;
        float pxHf = hPt / 72f * dpi * scale;
        int pxW = Mathf.Max(1, Mathf.RoundToInt(pxWf));
        int pxH = Mathf.Max(1, Mathf.RoundToInt(pxHf));
        Debug.Log($"[PDFium-Debug] Render target pxW={pxW}, pxH={pxH} (dpi={dpi}, scale={scale})");

        // create bitmap
        IntPtr bmp = Native_FPDFBitmap_Create(pxW, pxH, 1);
        Debug.Log($"[PDFium-Debug] FPDFBitmap_Create -> bmp={bmp}");
        if (bmp == IntPtr.Zero)
        {
            Debug.LogError("[PDFium-Debug] bitmap create failed");
            return null;
        }

        try
        {
            Native_FPDFBitmap_FillRect(bmp, 0, 0, pxW, pxH, 0xFFFFFFFF);

            IntPtr pageHandle = Native_FPDF_LoadPage(doc.doc, page - 1);
            Debug.Log($"[PDFium-Debug] FPDF_LoadPage -> pageHandle={pageHandle}");

            // test direct calls
            if (p_FPDF_GetPageSizeByIndexF != null)
            {
                try
                {
                    p_FPDF_GetPageSizeByIndexF(doc.doc, page - 1, out double twD, out double thD);
                    float tw = (float)twD;
                    float th = (float)thD;
                    Debug.Log($"[PDFium-TEST] direct p_FPDF_GetPageSizeByIndexF -> tw={twD}, th={thD}");
                }
                catch (Exception ex) { Debug.LogError("[PDFium-TEST] direct GetPageSizeByIndexF threw: " + ex); }
            }

            if (p_FPDF_GetPageWidthF != null && p_FPDF_GetPageHeightF != null)
            {
                try
                {
                    double w = p_FPDF_GetPageWidthF(pageHandle);
                    double h = p_FPDF_GetPageHeightF(pageHandle);
                    Debug.Log($"[PDFium-TEST] direct GetPageWidthF/HeightF -> w={w}, h={h}");
                }
                catch (Exception ex) { Debug.LogError("[PDFium-TEST] direct GetPageWidthF/HeightF threw: " + ex); }
            }

            if (pageHandle == IntPtr.Zero)
            {
                Debug.LogError("[PDFium-Debug] load page failed");
                return null;
            }

            try
            {
                Native_FPDF_RenderPageBitmap(bmp, pageHandle, 0, 0, pxW, pxH, 0, 0);
            }
            finally
            {
                Native_FPDF_ClosePage(pageHandle);
            }

            // get buffer + stride
            IntPtr buf = Native_FPDFBitmap_GetBuffer(bmp);
            int stride = Native_FPDFBitmap_GetStride(bmp);
            int bytes = stride * pxH;
            Debug.Log($"[PDFium-Debug] bitmap buffer ptr={buf}, stride={stride}, expectedBytes={bytes}");
            if (buf == IntPtr.Zero || stride <= 0)
            {
                Debug.LogError("[PDFium-Debug] invalid bitmap buffer or stride");
                return null;
            }

            // copy BGRA -> convert RGBA
            byte[] bgra = new byte[bytes];
            Marshal.Copy(buf, bgra, 0, bytes);

            byte[] rgba = new byte[pxW * pxH * 4];
            int di = 0;
            for (int y = 0; y < pxH; y++)
            {
                int si = y * stride;
                for (int x = 0; x < pxW; x++)
                {
                    // guard bounds just in case
                    if (si + 3 >= bgra.Length) { rgba[di + 0] = 0; rgba[di + 1] = 0; rgba[di + 2] = 0; rgba[di + 3] = 255; di += 4; si += 4; continue; }
                    byte b = bgra[si + 0];
                    byte g = bgra[si + 1];
                    byte r = bgra[si + 2];
                    byte a = bgra[si + 3];
                    rgba[di + 0] = r;
                    rgba[di + 1] = g;
                    rgba[di + 2] = b;
                    rgba[di + 3] = a;
                    si += 4; di += 4;
                }
            }

            var tex = new Texture2D(pxW, pxH, TextureFormat.RGBA32, false, false);
            tex.LoadRawTextureData(rgba);
            tex.Apply(false, false);

            var sprite = Sprite.Create(tex, new Rect(0, 0, pxW, pxH), new Vector2(0.5f, 0.5f), 100f);
            sprite.name = $"{Path.GetFileNameWithoutExtension(abs)}_p{page}";
            return sprite;
        }
        finally
        {
            Native_FPDFBitmap_Destroy(bmp);
        }
    }

    // ==== helpers ====
    private string ResolveAbsPath(string src)
    {
        try
        {
            if (string.IsNullOrEmpty(src) || src == ".")
                return Path.GetFullPath(_root ?? ".");
            string combined = Path.IsPathRooted(src) ? src : Path.Combine(_root ?? ".", src);
            return Path.GetFullPath(combined);
        }
        catch (Exception ex)
        {
            Debug.LogError("[Pdfium] ResolveAbsPath exception: " + ex);
            return src;
        }
    }

    private DocHandle GetOrOpen(string absPath)
    {
        if (_docs.TryGetValue(absPath, out var h) && h.doc != IntPtr.Zero) return h;

        if (!File.Exists(absPath))
            throw new FileNotFoundException($"PDF not found: {absPath}");

        Debug.Log($"[PDFium-Debug] GetOrOpen: trying to open '{absPath}'");
        IntPtr doc = Native_FPDF_LoadDocument(absPath, null);
        Debug.Log($"[PDFium-Debug] Native_FPDF_LoadDocument -> docPtr={doc}");

        if (doc == IntPtr.Zero)
        {
            Debug.LogError("[PDFium-Debug] LoadDocument failed: docPtr == IntPtr.Zero");
            throw new Exception("FPDF_LoadDocument failed");
        }
        int count = Native_FPDF_GetPageCount(doc);
        Debug.Log($"[PDFium-Debug] pageCount={count}");

        var dh = new DocHandle { doc = doc, pageCount = count };
        _docs[absPath] = dh;
        return dh;
    }

    private void OnDestroy()
    {
        foreach (var kv in _docs)
        {
            if (kv.Value.doc != IntPtr.Zero)
                Native_FPDF_CloseDocument(kv.Value.doc);
        }
        _docs.Clear();
        UnloadPdfium();
    }

    // ==== native loader & wrappers ====

    private bool LoadPdfiumNative(string dllFullPath)
    {
        if (_pdfiumHandle != IntPtr.Zero) return true;
        if (!File.Exists(dllFullPath))
        {
            Debug.LogError($"[PDFium] dll not found: {dllFullPath}");
            return false;
        }

        _pdfiumHandle = LoadLibrary(dllFullPath);
        int err = Marshal.GetLastWin32Error();
        if (_pdfiumHandle == IntPtr.Zero)
        {
            Debug.LogError($"[PDFium] LoadLibrary failed err={err}");
            return false;
        }

        IntPtr GetFn(string name)
        {
            var p = GetProcAddress(_pdfiumHandle, name);
            if (p == IntPtr.Zero) Debug.LogWarning($"[PDFium] symbol not found: {name}");
            return p;
        }

        try
        {
            // bind delegates - use GetFn and Marshal.GetDelegateForFunctionPointer
            p_FPDF_GetPageWidthF = Marshal.GetDelegateForFunctionPointer(GetFn("FPDF_GetPageWidthF"), typeof(DFPDF_GetPageWidthF)) as DFPDF_GetPageWidthF;
            p_FPDF_GetPageHeightF = Marshal.GetDelegateForFunctionPointer(GetFn("FPDF_GetPageHeightF"), typeof(DFPDF_GetPageHeightF)) as DFPDF_GetPageHeightF;

            p_FPDF_InitLibrary = Marshal.GetDelegateForFunctionPointer(GetFn("FPDF_InitLibrary"), typeof(DFPDF_InitLibrary)) as DFPDF_InitLibrary;
            p_FPDF_DestroyLibrary = Marshal.GetDelegateForFunctionPointer(GetFn("FPDF_DestroyLibrary"), typeof(DFPDF_DestroyLibrary)) as DFPDF_DestroyLibrary;
            p_FPDF_LoadDocument = Marshal.GetDelegateForFunctionPointer(GetFn("FPDF_LoadDocument"), typeof(DFPDF_LoadDocument)) as DFPDF_LoadDocument;
            p_FPDF_CloseDocument = Marshal.GetDelegateForFunctionPointer(GetFn("FPDF_CloseDocument"), typeof(DFPDF_CloseDocument)) as DFPDF_CloseDocument;
            p_FPDF_GetPageCount = Marshal.GetDelegateForFunctionPointer(GetFn("FPDF_GetPageCount"), typeof(DFPDF_GetPageCount)) as DFPDF_GetPageCount;
            p_FPDF_LoadPage = Marshal.GetDelegateForFunctionPointer(GetFn("FPDF_LoadPage"), typeof(DFPDF_LoadPage)) as DFPDF_LoadPage;
            p_FPDF_ClosePage = Marshal.GetDelegateForFunctionPointer(GetFn("FPDF_ClosePage"), typeof(DFPDF_ClosePage)) as DFPDF_ClosePage;
            p_FPDF_GetPageSizeByIndexF = Marshal.GetDelegateForFunctionPointer(GetFn("FPDF_GetPageSizeByIndexF"), typeof(DFPDF_GetPageSizeByIndexF)) as DFPDF_GetPageSizeByIndexF;

            p_FPDFBitmap_Create = Marshal.GetDelegateForFunctionPointer(GetFn("FPDFBitmap_Create"), typeof(DFPDFBitmap_Create)) as DFPDFBitmap_Create;
            p_FPDFBitmap_Destroy = Marshal.GetDelegateForFunctionPointer(GetFn("FPDFBitmap_Destroy"), typeof(DFPDFBitmap_Destroy)) as DFPDFBitmap_Destroy;
            p_FPDFBitmap_GetBuffer = Marshal.GetDelegateForFunctionPointer(GetFn("FPDFBitmap_GetBuffer"), typeof(DFPDFBitmap_GetBuffer)) as DFPDFBitmap_GetBuffer;
            p_FPDFBitmap_GetStride = Marshal.GetDelegateForFunctionPointer(GetFn("FPDFBitmap_GetStride"), typeof(DFPDFBitmap_GetStride)) as DFPDFBitmap_GetStride;
            p_FPDFBitmap_FillRect = Marshal.GetDelegateForFunctionPointer(GetFn("FPDFBitmap_FillRect"), typeof(DFPDFBitmap_FillRect)) as DFPDFBitmap_FillRect;
            p_FPDF_RenderPageBitmap = Marshal.GetDelegateForFunctionPointer(GetFn("FPDF_RenderPageBitmap"), typeof(DFPDF_RenderPageBitmap)) as DFPDF_RenderPageBitmap;
        }
        catch (Exception ex)
        {
            Debug.LogError("[PDFium] Bind delegates failed: " + ex);
            UnloadPdfium();
            return false;
        }

        Debug.Log($"[PDFium-BIND] p_FPDF_GetPageSizeByIndexF ptr={(GetFn("FPDF_GetPageSizeByIndexF"))}");
        Debug.Log($"[PDFium-BIND] p_FPDF_GetPageWidthF ptr={(GetFn("FPDF_GetPageWidthF"))}");
        Debug.Log($"[PDFium-BIND] p_FPDF_GetPageHeightF ptr={(GetFn("FPDF_GetPageHeightF"))}");
        Debug.Log($"[PDFium-BIND] delegate bound: GetPageSizeByIndexF != null? {p_FPDF_GetPageSizeByIndexF != null}");
        Debug.Log($"[PDFium-BIND] delegate bound: GetPageWidthF != null? {p_FPDF_GetPageWidthF != null}");
        Debug.Log($"[PDFium-BIND] delegate bound: GetPageHeightF != null? {p_FPDF_GetPageHeightF != null}");


        return true;
    }

    private void UnloadPdfium()
    {
        try
        {
            p_FPDF_DestroyLibrary?.Invoke();
        }
        catch { }

        if (_pdfiumHandle != IntPtr.Zero)
        {
            FreeLibrary(_pdfiumHandle);
            _pdfiumHandle = IntPtr.Zero;
        }
    }

    // wrapper-helpers (native calls via delegates)
    private void Native_FPDF_InitLibrary() => p_FPDF_InitLibrary?.Invoke();
    private void Native_FPDF_DestroyLibrary() => p_FPDF_DestroyLibrary?.Invoke();
    private IntPtr Native_FPDF_LoadDocument(string path, string pwd) => p_FPDF_LoadDocument != null ? p_FPDF_LoadDocument(path, pwd) : IntPtr.Zero;
    private void Native_FPDF_CloseDocument(IntPtr doc) => p_FPDF_CloseDocument?.Invoke(doc);
    private int Native_FPDF_GetPageCount(IntPtr doc) => p_FPDF_GetPageCount != null ? p_FPDF_GetPageCount(doc) : 0;
    private IntPtr Native_FPDF_LoadPage(IntPtr doc, int idx) => p_FPDF_LoadPage != null ? p_FPDF_LoadPage(doc, idx) : IntPtr.Zero;
    private void Native_FPDF_ClosePage(IntPtr ph) => p_FPDF_ClosePage?.Invoke(ph);

    // IMPORTANT: delegate expects out double -> we convert to floats for the rest of the code
    private int Native_FPDF_GetPageSizeByIndexF(IntPtr doc, int idx, out double w, out double h)
    {
        if (p_FPDF_GetPageSizeByIndexF != null)
            return p_FPDF_GetPageSizeByIndexF(doc, idx, out w, out h);
        w = h = 0.0;
        return 0;
    }

    private IntPtr Native_FPDFBitmap_Create(int w, int h, int a) => p_FPDFBitmap_Create != null ? p_FPDFBitmap_Create(w, h, a) : IntPtr.Zero;
    private void Native_FPDFBitmap_Destroy(IntPtr b) => p_FPDFBitmap_Destroy?.Invoke(b);
    private IntPtr Native_FPDFBitmap_GetBuffer(IntPtr b) => p_FPDFBitmap_GetBuffer != null ? p_FPDFBitmap_GetBuffer(b) : IntPtr.Zero;
    private int Native_FPDFBitmap_GetStride(IntPtr b) => p_FPDFBitmap_GetStride != null ? p_FPDFBitmap_GetStride(b) : 0;
    private void Native_FPDFBitmap_FillRect(IntPtr b, int l, int t, int w, int h, uint c) => p_FPDFBitmap_FillRect?.Invoke(b, l, t, w, h, c);
    private void Native_FPDF_RenderPageBitmap(IntPtr b, IntPtr page, int sx, int sy, int sx2, int sy2, int rot, int flags) => p_FPDF_RenderPageBitmap?.Invoke(b, page, sx, sy, sx2, sy2, rot, flags);

    // === TEMP: Test sygnatur i metod rozmiaru strony ===
    // Wstaw do PdfiumSourceProvider (np. pod innymi metodami) i wywo³aj TestPageSizeSignatures(absPath, pageIndex)
    private void TestPageSizeSignatures(string absPath, int pageIndex)
    {
        Debug.Log("[PDFium-TEST] Starting page-size signatures test");

        // 1) upewnij siê, ¿e biblioteka i podstawowe delegaty s¹ zbindowane
        if (!LoadPdfiumNative(Path.Combine(Application.dataPath, "Plugins", "x86_64", "pdfium.dll")))
        {
            Debug.LogError("[PDFium-TEST] LoadPdfiumNative failed");
            return;
        }
        Native_FPDF_InitLibrary();

        // 2) za³aduj dokument i stronê
        IntPtr doc = Native_FPDF_LoadDocument(absPath, null);
        Debug.Log($"[PDFium-TEST] LoadDocument -> docPtr={doc}");
        if (doc == IntPtr.Zero) return;
        IntPtr pageHandle = Native_FPDF_LoadPage(doc, pageIndex);
        Debug.Log($"[PDFium-TEST] LoadPage -> pageHandle={pageHandle}");

        // 3) Test A: oryginalny delegate jako OUT float (jeœli masz go zdefiniowanego)
        try
        {
            // stworzymy dynamicznie delegate z GetProcAddress, aby przetestowaæ
            IntPtr p = GetProcAddress(_pdfiumHandle, "FPDF_GetPageSizeByIndexF");
            Debug.Log($"[PDFium-TEST] GetProcAddress FPDF_GetPageSizeByIndexF -> {p}");
            if (p != IntPtr.Zero)
            {
                // spróbuj wersji float: int func(void* doc, int page_index, float* w, float* h)
                var delFloat = Marshal.GetDelegateForFunctionPointer(p, typeof(FuncIntPtrIntOutFloat)) as FuncIntPtrIntOutFloat;
                if (delFloat != null)
                {
                    try
                    {
                        float fw = 0, fh = 0;
                        int res = delFloat(doc, pageIndex, out fw, out fh);
                        Debug.Log($"[PDFium-TEST] FPDF_GetPageSizeByIndexF (float out) -> res={res}, w={fw}, h={fh}");
                    }
                    catch (Exception exf)
                    {
                        Debug.LogError("[PDFium-TEST] calling float-variant threw: " + exf);
                    }
                }
                else Debug.Log("[PDFium-TEST] delFloat == null");
            }
        }
        catch (Exception e)
        {
            Debug.LogError("[PDFium-TEST] Test float-variant exception: " + e);
        }

        // 4) Test B: wersja double: int func(void* doc, int page_index, double* w, double* h)
        try
        {
            IntPtr p2 = GetProcAddress(_pdfiumHandle, "FPDF_GetPageSizeByIndexF");
            if (p2 != IntPtr.Zero)
            {
                var delDouble = Marshal.GetDelegateForFunctionPointer(p2, typeof(FuncIntPtrIntOutDouble)) as FuncIntPtrIntOutDouble;
                if (delDouble != null)
                {
                    try
                    {
                        double dw = 0, dh = 0;
                        int res2 = delDouble(doc, pageIndex, out dw, out dh);
                        Debug.Log($"[PDFium-TEST] FPDF_GetPageSizeByIndexF (double out) -> res={res2}, w={dw}, h={dh}");
                    }
                    catch (Exception exd)
                    {
                        Debug.LogError("[PDFium-TEST] calling double-variant threw: " + exd);
                    }
                }
                else Debug.Log("[PDFium-TEST] delDouble == null");
            }
        }
        catch (Exception e)
        {
            Debug.LogError("[PDFium-TEST] Test double-variant exception: " + e);
        }

        // 5) Test C: FPDF_GetPageWidthF/FPDF_GetPageHeightF (powinny przyjmowaæ page handle)
        try
        {
            IntPtr pw = GetProcAddress(_pdfiumHandle, "FPDF_GetPageWidthF");
            IntPtr ph = GetProcAddress(_pdfiumHandle, "FPDF_GetPageHeightF");
            Debug.Log($"[PDFium-TEST] GetProcAddress GetPageWidthF -> {pw}, GetPageHeightF -> {ph}");
            if (pw != IntPtr.Zero && ph != IntPtr.Zero)
            {
                var delW = Marshal.GetDelegateForFunctionPointer(pw, typeof(FuncPageToDouble)) as FuncPageToDouble;
                var delH = Marshal.GetDelegateForFunctionPointer(ph, typeof(FuncPageToDouble)) as FuncPageToDouble;
                if (delW != null && delH != null)
                {
                    try
                    {
                        double w = delW(pageHandle);
                        double h = delH(pageHandle);
                        Debug.Log($"[PDFium-TEST] FPDF_GetPageWidthF/HeightF -> width={w}, height={h}");
                    }
                    catch (Exception ex)
                    {
                        Debug.LogError("[PDFium-TEST] calling GetPageWidthF/HeightF threw: " + ex);
                    }
                }
            }
        }
        catch (Exception e)
        {
            Debug.LogError("[PDFium-TEST] Test GetPageWidthF/HeightF exception: " + e);
        }

        // cleanup
        if (pageHandle != IntPtr.Zero) Native_FPDF_ClosePage(pageHandle);
        if (doc != IntPtr.Zero) Native_FPDF_CloseDocument(doc);
        Native_FPDF_DestroyLibrary();
    }

    // pomocnicze delegate-typy dla Marshal.GetDelegateForFunctionPointer (internal)
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int FuncIntPtrIntOutFloat(IntPtr doc, int page_index, out float w, out float h);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int FuncIntPtrIntOutDouble(IntPtr doc, int page_index, out double w, out double h);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate double FuncPageToDouble(IntPtr page);

    // uruchom rêcznie z Inspektora: kliknij trzy kropki komponentu i wybierz "Run Pdfium Page Tests"
    [ContextMenu("Run Pdfium Page Tests")]
    private void RunPdfiumPageTests()
    {
        try
        {
            // ustaw _root tylko dla testu (opcjonalnie, jeœli chcesz u¿yæ ResolveAbsPath)
            _root = Path.Combine(Application.dataPath, "Resources", "CompendiumResources");

            string testRelative = "WFRP2ed/WFRP2ed.pdf";
            string abs = ResolveAbsPath(testRelative);
            Debug.Log($"[PDFium-TEST] ResolveAbsPath -> '{abs}', exists? {File.Exists(abs)}");

            // upewnij siê, ¿e pdfium jest za³adowany i zainicjalizowany
            if (!LoadPdfiumNative(Path.Combine(Application.dataPath, "Plugins", "x86_64", "pdfium.dll")))
            {
                Debug.LogError("[PDFium-TEST] LoadPdfiumNative failed.");
                return;
            }
            Native_FPDF_InitLibrary();

            // spróbuj otworzyæ dokument
            IntPtr doc = Native_FPDF_LoadDocument(abs, null);
            Debug.Log($"[PDFium-TEST] Native_FPDF_LoadDocument -> docPtr={doc}");
            if (doc == IntPtr.Zero)
            {
                Debug.LogError("[PDFium-TEST] LoadDocument failed (doc == IntPtr.Zero).");
                return;
            }

            int pageCount = Native_FPDF_GetPageCount(doc);
            Debug.Log($"[PDFium-TEST] pageCount = {pageCount}");
            if (pageCount <= 0)
            {
                Native_FPDF_CloseDocument(doc);
                Debug.LogError("[PDFium-TEST] empty document or GetPageCount failed.");
                return;
            }

            int testIndex = 0; // index 0-based
            if (testIndex < 0 || testIndex >= pageCount)
            {
                Debug.LogError($"[PDFium-TEST] testIndex {testIndex} out of range.");
                Native_FPDF_CloseDocument(doc);
                return;
            }

            // najpierw spróbuj bez LoadPage: GetPageSizeByIndexF (bez page handle)
            int got = Native_FPDF_GetPageSizeByIndexF(doc, testIndex, out double wPtD, out double hPtD);

            // detailed logs for test-run
            Debug.Log($"[PDFium-TEST-RAW] GetPageSizeByIndexF -> got={got}, wPtD={wPtD}, hPtD={hPtD}");
            if (double.IsNaN(wPtD) || double.IsNaN(hPtD)) Debug.LogWarning("[PDFium-TEST] native returned NaN");
            if (double.IsInfinity(wPtD) || double.IsInfinity(hPtD)) Debug.LogWarning("[PDFium-TEST] native returned Infinity");

            long wBitsT = BitConverter.DoubleToInt64Bits(wPtD);
            long hBitsT = BitConverter.DoubleToInt64Bits(hPtD);
            Debug.Log($"[PDFium-TEST-BITS] wBits=0x{wBitsT:X}, hBits=0x{hBitsT:X}");

            float wPtT = (float)wPtD;
            float hPtT = (float)hPtD;
            Debug.Log($"[PDFium-TEST-CAST] cast -> wPt=(float){wPtT}, hPt=(float){hPtT}");

            float pxWfT = wPtT / 72f * dpi * 1f;
            float pxHfT = hPtT / 72f * dpi * 1f;
            Debug.Log($"[PDFium-TEST-MATH] pxWf={pxWfT}, pxHf={pxHfT}");


            // jeœli nie dzia³a, jako fallback sprawdŸ z page handle i FPDF_GetPageWidthF/HeightF
            if (got == 0 || hPtD <= 0.0)
            {
                IntPtr pageHandle = Native_FPDF_LoadPage(doc, testIndex);
                Debug.Log($"[PDFium-TEST] LoadPage -> pageHandle={pageHandle}");
                if (pageHandle == IntPtr.Zero)
                {
                    Debug.LogError("[PDFium-TEST] LoadPage failed.");
                    Native_FPDF_CloseDocument(doc);
                    return;
                }

                try
                {
                    if (p_FPDF_GetPageWidthF != null && p_FPDF_GetPageHeightF != null)
                    {
                        try
                        {
                            double w2 = p_FPDF_GetPageWidthF(pageHandle);
                            double h2 = p_FPDF_GetPageHeightF(pageHandle);
                            Debug.Log($"[PDFium-TEST] GetPageWidthF/HeightF -> w={w2}, h={h2}");
                            wPtD = w2; hPtD = h2;
                        }
                        catch (Exception ex)
                        {
                            Debug.LogError("[PDFium-TEST] calling GetPageWidthF/HeightF threw: " + ex);
                        }
                    }
                }
                finally
                {
                    Native_FPDF_ClosePage(pageHandle);
                }
            }

            Debug.Log($"[PDFium-TEST] Final page dims => wPtD={wPtD}, hPtD={hPtD}");

            // cleanup
            Native_FPDF_CloseDocument(doc);
            Native_FPDF_DestroyLibrary();
        }
        catch (Exception ex)
        {
            Debug.LogError("[PDFium-TEST] Exception: " + ex);
        }
    }


    // helper: ensures we loaded pdfium (but does not call Init() heavy tests)
    private bool EnsurePdfiumLoadedForTest()
    {
        // je¿eli handle==0 spróbuj za³adowaæ
        if (_pdfiumHandle == IntPtr.Zero)
        {
            string dllPath = Path.Combine(Application.dataPath, "Plugins", "x86_64", "pdfium.dll");
            if (!LoadPdfiumNative(dllPath)) return false;
            // po bindowaniu nie wywo³ujemy InitLibrary tutaj automatycznie
        }

        // sanity
        Debug.Log($"[PDFium-TEST] _pdfiumHandle={_pdfiumHandle}");
        Debug.Log($"[PDFium-TEST] delegates: GetPageSizeByIndexF != null? {p_FPDF_GetPageSizeByIndexF != null}, GetPageWidthF != null? {p_FPDF_GetPageWidthF != null}");
        return true;
    }

}
