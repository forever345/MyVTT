using System;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

public class PortraitSourceEndpoint : MonoBehaviour
{
    [Header("Binding")]
    public string actorId;        // jeœli puste, spróbujemy pobraæ z IActorContextProvider
    public Image previewTarget;   // opcjonalnie – do podgl¹du

    public void SetSpriteAndPush(Sprite s)
    {
        // 0) resolve actorId
        string aid = actorId;
        if (string.IsNullOrWhiteSpace(aid))
        {
            var ctx = GetComponentInParent<IActorContextProvider>();
            if (ctx != null)
            {
                try { aid = ctx.ActorId; } catch { }
                if (string.IsNullOrWhiteSpace(aid))
                    try { aid = ctx.GetActorId(); } catch { }
            }
        }
        if (string.IsNullOrWhiteSpace(aid)) { Debug.LogWarning("[PortraitSource] No ActorId"); return; }

        // 1) ustaw podgl¹d (jeœli przypiêty)
        if (previewTarget) previewTarget.sprite = s;

        // 2) zapisz sprite do TEMP i uzyskaj œcie¿kê wzglêdn¹
        var rel = SaveSpriteToTemp(aid, s); // np. "assets/portrait.png"
        if (rel == null) return;

        // 3) Push do mostka (SSOT-first)
#if UNITY_2022_3_OR_NEWER
        var bridge = FindFirstObjectByType<ActorValueBridge>(FindObjectsInactive.Include);
#else
        var bridge = FindObjectOfType<ActorValueBridge>();
#endif
        if (bridge != null)
            bridge.Push(aid, SheetKeys.Portrait, rel, ValueOrigin.Runtime);
    }

    static string SaveSpriteToTemp(string actorName, Sprite s)
    {
        if (s == null || s.texture == null) return null;

        try
        {
            var dir = PathConfig.TempActorFolder(actorName); // Twój helper do TEMP aktora
            var assets = Path.Combine(dir, "assets");
            Directory.CreateDirectory(assets);
            var full = Path.Combine(assets, "portrait.png");

            // Wytnij w³aœciwy rect z atlasu jeœli trzeba
            var tex = s.texture;
            var r = s.rect;

            Texture2D copy = new Texture2D((int)r.width, (int)r.height, TextureFormat.RGBA32, false);
            var pixels = tex.GetPixels((int)r.x, (int)r.y, (int)r.width, (int)r.height);
            copy.SetPixels(pixels);
            copy.Apply();

            var png = copy.EncodeToPNG();
            File.WriteAllBytes(full, png);

            return "assets/portrait.png"; // œcie¿ka wzglêdna wzglêdem katalogu TEMP aktora
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[PortraitSource] SaveSpriteToTemp error: " + ex.Message);
            return null;
        }
    }
}
