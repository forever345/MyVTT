using System;
using System.Collections.Generic;
using UnityEngine;
using System.IO;

public class ActorValueBridge : MonoBehaviour
{
    // === DEBUG / LOGGING ===
    public enum LogLevel { Error = 0, Warning = 1, Info = 2, Verbose = 3 }

    public event System.Action<string, string> OnActorRenamed; // (oldId, newId)

    public bool IsMutating { get; private set; }

    [Header("Debug")]
    [Tooltip("Globalna głośność logów z Bridge.")]
    public LogLevel logLevel = LogLevel.Warning;

    [Tooltip("Dodatkowy, stary przełącznik gadatliwości (pozostawiony dla zgodności).")]
    public bool verboseLogging = false;

    [Tooltip("Czy przez chwilę po starcie sceny pomijać ostrzeżenia o pustym ActorId (endpointy zdążą pobrać kontekst)?")]
    public bool suppressEmptyIdWarningsAtStartup = true;

    [Tooltip("Długość 'grace period' po starcie sceny.")]
    [Range(0f, 3f)] public float startupGraceSeconds = 0.5f;

    [Header("Discovery & Endpoints")]
    [Tooltip("Jeśli puste, w Awake zeskanuje całą scenę i dopnie wszystkie MonoBehaviours implementujące IActorValueEndpoint.")]
    public List<MonoBehaviour> endpoints = new();

    readonly List<IActorValueEndpoint> _eps = new List<IActorValueEndpoint>();
    bool _isBroadcasting;

    public static IActorStore Store => GameState.Instance;

    // === Helpers do logowania (używaj zamiast gołych Debug.Log*) ===
    void LogV(string msg) { if (logLevel >= LogLevel.Verbose || verboseLogging) Debug.Log(msg); }
    void LogI(string msg) { if (logLevel >= LogLevel.Info) Debug.Log(msg); }
    void LogW(string msg) { if (logLevel >= LogLevel.Warning) Debug.LogWarning(msg); }
    void LogE(string msg) { Debug.LogError(msg); }

    void Awake()
    {
#if UNITY_2022_3_OR_NEWER
        var all = (endpoints.Count == 0)
            ? FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            : endpoints.ToArray();
#else
        var all = (endpoints.Count == 0) ? FindObjectsOfType<MonoBehaviour>() : endpoints.ToArray();
#endif
        _eps.Clear();
        foreach (var mb in all) TryRegister(mb);
    }

    void OnDestroy()
    {
        foreach (var ep in _eps)
        {
            try { ep.OnValueChanged -= HandleLocalChange; } catch { }
        }
        _eps.Clear();
    }

    public bool TryRegister(MonoBehaviour mb)
    {
        if (mb == null) return false;

        if (!(mb is IActorValueEndpoint ep))
            return false;

        if (string.IsNullOrWhiteSpace(ep.ActorId))
        {
            // Grace period na starcie (unikamy spamu kiedy konteksty jeszcze nie zdążyły nadać ActorId)
            if (!(suppressEmptyIdWarningsAtStartup && Time.timeSinceLevelLoad < startupGraceSeconds))
                LogW($"[Bridge] Skip register: {mb.GetType().Name} ma pusty ActorId (endpoint poczeka na kontekst).");
            return false;
        }

        // 2) Duplikaty OUT
        if (_eps.Contains(ep))
            return false;

        // 3) Rejestracja + subskrypcja
        _eps.Add(ep);
        ep.OnValueChanged += HandleLocalChange;

        LogI($"[Bridge] Registered endpoint: {mb.GetType().Name} (actor='{ep.ActorId}')");

        // 4) Natychmiastowa inicjalizacja wartości z SSOT
        try
        {
            var mi = mb.GetType().GetMethod("PullAll",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);

            if (mi != null)
            {
                mi.Invoke(mb, null); // np. TMPTextSinkEndpoint.PullAll()
            }
            else
            {
                // fallback: globalne odświeżenie sinków tego aktora
                RefreshSinks(ep.ActorId);
            }
        }
        catch
        {
            // nic — rejestracja i tak się udała
        }

        return true;
    }

    public bool TryUnregister(MonoBehaviour mb)
    {
        if (!(mb is IActorValueEndpoint ep)) return false;
        if (!_eps.Remove(ep)) return false;
        ep.OnValueChanged -= HandleLocalChange;
        return true;
    }

    /// <summary>Publiczny „push” z systemu – ale tylko do SSOT; sinki same potem pociągną (pull).</summary>
    public void Push(string actorId, string key, string value, ValueOrigin origin = ValueOrigin.Bridge)
    {
        LogI($"[Bridge] Push actor='{actorId}' key='{key}' v='{value}' origin={origin}");
        BroadcastChange(src: null, actorId, key, value, origin);
    }

    // === Event z endpointów (edytowalne pola/UI) ===
    public void HandleLocalChange(IActorValueEndpoint ep, string key, string value, ValueOrigin origin)
    {
        if (ep == null || string.IsNullOrWhiteSpace(key)) return;

        string actorId = ep.ActorId;
        if (string.IsNullOrWhiteSpace(actorId))
            return;

        // 1) wpis do SSOT
        Store.Set(actorId, key, value);
        Store.SaveSession();

        LogI($"[Bridge] Local change from {ep.GetType().Name} actor='{actorId}' key='{key}' value='{value}' origin={origin}");

        // Rozgłoś do odbiorników + SSOT merge
        BroadcastChange(ep, actorId, key, value, origin);
    }

    /// <summary>
    /// SSOT-first: 1) zapis do DTO/Runtime, 2) prośba do sinków by same odczytały (pull).
    /// </summary>
    void BroadcastChange(IActorValueEndpoint src, string actorId, string key, string newValue, ValueOrigin origin)
    {
        LogV($"[Bridge] Broadcast → actor='{actorId}' key='{key}' value='{newValue}' (origin={origin})");

        if (string.IsNullOrWhiteSpace(actorId) || string.IsNullOrWhiteSpace(key)) return;
        if (_isBroadcasting) return;

        _isBroadcasting = true;
        try
        {
            // 1) SSOT (i ewentualny rename w środku)
            MergeIntoDTOAndRuntime(actorId, key, newValue);

            // ⛔ Specjalny przypadek: rename
            var kNorm = SheetKeys.Normalize(key);
            if (kNorm == SheetKeys.Name)
            {
                // RenameActor() wywołane w Merge... już: przepięło runtime, przeniosło TEMP,
                // zrobiło HydrateRuntimeFromSSOT(newId) oraz RefreshSinks(newId).
                LogV("[Bridge] Name-change: skip hydrate/pull for oldId (handled in RenameActor).");
                return;
            }

            // 1.5) Hydratacja runtime z SSOT dla zwykłych kluczy
            HydrateRuntimeFromSSOT(actorId, key);

            // 2) Pull do kompatybilnych sinków (dla tego samego actorId i klucza)
            for (int i = 0; i < _eps.Count; i++)
            {
                var ep = _eps[i];
                if (ep == null) continue;
                if (ReferenceEquals(ep, src)) continue;
                if (!string.Equals(ep.ActorId, actorId, StringComparison.Ordinal)) continue;
                if (!ep.CanAccept(key)) continue;

                if (ep is IActorValueSinkPull pullable)
                {
                    pullable.PullFromStore(actorId, key, Store);
                }
            }
        }
        finally { _isBroadcasting = false; }
    }

    // Minimalny merge do DTO i Runtime (HP/MaxHP/Initiative + ogólne sheetValues)
    void MergeIntoDTOAndRuntime(string actorId, string key, string value)
    {
        LogV($"[Bridge] SSOT update → actor='{actorId}' set {key}='{value}'");

        // === DTO (SSOT) ===
        var gs = GameState.Instance;
        if (gs != null)
        {
            gs.TouchActorDTO(actorId, dto =>
            {
                dto.actorName ??= actorId;
                dto.sheetValues ??= new Dictionary<string, string>(StringComparer.Ordinal);

                // SSOT mapka – zawsze aktualizujemy klucz:
                dto.sheetValues[key] = value ?? string.Empty;

                if (key == SheetKeys.Name)
                {
                    // 1) Zaktualizuj nazwę w DTO
                    var newId = string.IsNullOrWhiteSpace(value) ? actorId : value.Trim();
                    dto.actorName = newId;

                    // 2) Od razu przepnij runtime + UI i zakończ (bez dalszego flow dla starego id)
                    gs.SaveSession(); // zachowaj zmiany zanim przepniemy UI
                    RenameActor(actorId, newId);
                    return; // <-- KLUCZOWE: nie rób poniższego "Runtime" dla starego id
                }
                else if (key == SheetKeys.HP && int.TryParse(value, out var hp))
                {
                    dto.hp = Mathf.Clamp(hp, 0, Mathf.Max(1, dto.hpMax));
                }
                else if (key == SheetKeys.MaxHP && int.TryParse(value, out var hpMax))
                {
                    dto.hpMax = Mathf.Max(1, hpMax);
                    dto.hp = Mathf.Clamp(dto.hp, 0, dto.hpMax);
                }
                else if ((key == SheetKeys.Initiative || key == SheetKeys.Init) && int.TryParse(value, out var init))
                {
                    dto.initiative = init;
                }
                else if (key == SheetKeys.Portrait)
                {
                    dto.portraitPath = value ?? string.Empty;
                }
                else
                {
#if UNITY_EDITOR
                    LogV($"[Bridge] MergeIntoDTOAndRuntime: brak specjalnej obsługi dla key='{key}', zapisuję jako zwykłe sheetValue.");
#endif
                }
            });

            // zapis dla kluczy innych niż Name; dla Name już zapisaliśmy przed return
            if (key != SheetKeys.Name)
                gs.SaveSession();
        }
    }

    public void RefreshSinks(string actorId)
    {
        if (string.IsNullOrWhiteSpace(actorId)) return;
        var store = Store;
        var dto = store?.Find(actorId);

        var keys = new HashSet<string>(StringComparer.Ordinal);
        if (dto?.sheetValues != null)
            foreach (var k in dto.sheetValues.Keys) keys.Add(SheetKeys.Normalize(k));

        keys.Add(SheetKeys.HP);
        keys.Add(SheetKeys.MaxHP);
        keys.Add(SheetKeys.Initiative);
        keys.Add(SheetKeys.Init);
        keys.Add(SheetKeys.Portrait);
        keys.Add(SheetKeys.Name);

        // Pull z SSOT (DTO)
        string Pull(string k)
        {
            if (dto == null) return null;

            var kn = SheetKeys.Normalize(k);

            // 1) sheetValues – tylko niepuste
            if (dto.sheetValues != null && dto.sheetValues.TryGetValue(kn, out var vv) && !string.IsNullOrWhiteSpace(vv))
                return vv;

            // 2) prymitywy z DTO – tylko niepuste
            if (ActorKeyMapper.TryReadPrimitive(dto, kn, out var pv) && !string.IsNullOrWhiteSpace(pv))
                return pv;

            // 3) TWARDY FALLBACK DLA PORTRETU:
            if (kn == SheetKeys.Portrait)
            {
                // a) jeśli DTO ma ścieżkę – zwróć ją (nawet jeśli mapper oddał pustkę)
                if (!string.IsNullOrWhiteSpace(dto.portraitPath))
                    return dto.portraitPath;

                // b) jeśli w TempActors istnieje domyślny plik – zwróć logiczną ścieżkę względną
                var abs = TempActorIO.TempAbsPath(actorId, "assets/portrait.png");
                if (!string.IsNullOrEmpty(abs) && System.IO.File.Exists(abs))
                    return "assets/portrait.png";
            }

            return null;
        }

        int touched = 0;
        for (int i = 0; i < _eps.Count; i++)
        {
            var ep = _eps[i];
            if (ep == null) continue;

            // ep powinien być MonoBehaviour, bo endpointy to skrypty
            var mb = ep as MonoBehaviour;
            if (!mb) continue;

            // Bezpieczniki aktywności
            if (!mb.gameObject.activeInHierarchy) continue;
            if (!mb.isActiveAndEnabled) continue;

            // Ustal właściwe actorId endpointu (ep.ActorId albo z kontekstu)
            string epId = ep.ActorId;
            if (string.IsNullOrWhiteSpace(epId))
            {
                var ctx = mb.GetComponentInParent<IActorContextProvider>(true) ?? mb.GetComponent<IActorContextProvider>();
                epId = ctx?.GetActorId();
            }

            if (!string.Equals(epId, actorId, StringComparison.Ordinal)) continue;

            foreach (var k in keys)
            {
                if (!ep.CanAccept(k)) continue;
                var val = Pull(k) ?? string.Empty;
                ep.SetValue(k, val); // pull-only do UI
                touched++;
            }
        }


#if UNITY_EDITOR
        if (logLevel >= LogLevel.Verbose || verboseLogging)
            Debug.Log($"[Bridge] RefreshSinks('{actorId}') keys={keys.Count} endpointsUpdated={touched}");
#endif
    }

    public void PushInitiative(string actorId, int value)
    {
        if (string.IsNullOrWhiteSpace(actorId)) return;
        Push(actorId, "Initiative", value.ToString(), ValueOrigin.Runtime);
        LogI($"[Bridge] PushInitiative actor='{actorId}' v={value}");
    }

    public void SetPortraitFromPreview(string actorId, Sprite sprite)
    {
        if (string.IsNullOrWhiteSpace(actorId) || sprite == null) return;

        // 1) Zapis portretu do _GameSaves/TempActors/<actor>/assets/portrait.png
        bool ok = TempActorService.SavePortraitFromSprite(actorId, sprite);
        if (!ok)
        {
            LogW($"[Bridge] SetPortraitFromPreview: zapis PNG nieudany dla '{actorId}'.");
            return;
        }

        // 2) SSOT-first: ustaw ścieżkę względną w Store (to uruchomi Merge + SaveSession)
        //    Używamy origin=Runtime, bo pochodzi z runtime-UI, ale to bez znaczenia dla logiki.
        Push(actorId, SheetKeys.Portrait, "assets/portrait.png", ValueOrigin.Runtime);

        // 3) Po zapisie pliku i aktualizacji SSOT – pull do wszystkich sinków
        RefreshSinks(actorId);

        // (opcjonalnie) tu można by zaplanować snapshot „z SSOT”, ale na razie nie ruszamy snapshotów
    }

    private void RenameActor(string oldId, string newId)
    {
        if (string.IsNullOrWhiteSpace(oldId) || string.IsNullOrWhiteSpace(newId)) return;
        if (string.Equals(oldId, newId, System.StringComparison.Ordinal)) return;

        IsMutating = true; // blokada krótkiej transakcji
        try
        {
            // 0) PRZENIEŚ TEMP: to musi być PIERWSZE, by rel "assets/portrait.png" działał od razu dla newId
            try { TempActorService.RenameTempFolderIfNameChanged(oldId, newId); } catch { /* ignore */ }

            // 1) Runtime/registry przepięcie
            var reg = GetRegistry();
            try { reg?.RenameActorRuntime(oldId, newId); } catch { /* ignore */ }

            // 2) Powiadom konteksty/UI o zmianie ActorId (SimpleActorContextProvider się przepnie)
            OnActorRenamed?.Invoke(oldId, newId);

            // 3) Upewnij się, że portret fizycznie istnieje pod nową nazwą (fallback)
            //    Jeśli pliku nie ma, a runtime trzyma sprite — zapisz go.
            try
            {
                var rt = reg ? reg.FindByName(newId) : null;
                var portraitAbs = Path.Combine(PathConfig.TempActorFolder(newId), "assets/portrait.png").Replace('\\', '/');
                if (rt && rt.portrait && !File.Exists(portraitAbs))
                    TempActorService.SavePortraitFromSprite(newId, rt.portrait);
            }
            catch { /* ignore */ }

            // 4) Zasil runtime z SSOT (teraz ścieżki już wskazują na przeniesiony folder)
            HydrateRuntimeFromSSOT(newId, null);

            // 5) Pull do sinków po nowym ID
            RefreshSinks(newId);

            // 6) Odśwież widoki oparte na registry (ActorBar/InitBar)
#if UNITY_2022_3_OR_NEWER
            var actorBarBridge = UnityEngine.Object.FindFirstObjectByType<ActorBarBridge>(UnityEngine.FindObjectsInactive.Include);
            var initBar = UnityEngine.Object.FindFirstObjectByType<InitiativeBarController>(UnityEngine.FindObjectsInactive.Include);
#else
        var actorBarBridge = UnityEngine.Object.FindObjectOfType<ActorBarBridge>();
        var initBar        = UnityEngine.Object.FindObjectOfType<InitiativeBarController>();
#endif
            try { actorBarBridge?.SyncFromRegistry(); } catch { /* ignore */ }
            try { initBar?.RenameEntry(oldId, newId); initBar?.RefreshViewsFromRegistry(); } catch { /* ignore */ }

            // 7) Opcjonalny globalny „kick”
            try
            {
                var t = System.Type.GetType("UIRefresh");
                var m = t?.GetMethod("RefreshBars",
                        System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
                m?.Invoke(null, null);
            }
            catch { /* ignore */ }
        }
        finally
        {
            IsMutating = false;
        }
    }

    private ActorsRegistry GetRegistry()
    {
#if UNITY_2022_3_OR_NEWER
        return UnityEngine.Object.FindFirstObjectByType<ActorsRegistry>(UnityEngine.FindObjectsInactive.Include);
#else
    return UnityEngine.Object.FindObjectOfType<ActorsRegistry>();
#endif
    }

    void HydrateRuntimeFromSSOT(string actorId, string changedKey = null)
    {
        var reg = GetRegistry();
        var rt = reg ? reg.FindByName(actorId) : null;
        var dto = Store?.Find(actorId);
        if (rt == null || dto == null) return;

        string K(string k) => SheetKeys.Normalize(k);

        var kChanged = changedKey != null ? K(changedKey) : null;

        // HP
        if (kChanged == null || kChanged == K(SheetKeys.HP))
        {
            if (int.TryParse(ReadSSOTValue(dto, SheetKeys.HP), out var hp))
                rt.hp = Mathf.Clamp(hp, 0, Mathf.Max(1, rt.hpMax));
        }

        // MaxHP
        if (kChanged == null || kChanged == K(SheetKeys.MaxHP))
        {
            if (int.TryParse(ReadSSOTValue(dto, SheetKeys.MaxHP), out var mh))
            {
                rt.hpMax = Mathf.Max(1, mh);
                rt.hp = Mathf.Clamp(rt.hp, 0, rt.hpMax);
            }
        }

        // Initiative (obsługa obu aliasów: Initiative / Init)
        if (kChanged == null || kChanged == K(SheetKeys.Initiative) || kChanged == K(SheetKeys.Init))
        {
            var initStr = ReadSSOTValue(dto, SheetKeys.Initiative) ?? ReadSSOTValue(dto, SheetKeys.Init);
            if (int.TryParse(initStr, out var init))
            {
#if UNITY_2022_3_OR_NEWER
                var initBar = UnityEngine.Object.FindFirstObjectByType<InitiativeBarController>(UnityEngine.FindObjectsInactive.Include);
#else
        var initBar = UnityEngine.Object.FindObjectOfType<InitiativeBarController>();
#endif
                try { initBar?.AddOrUpdate(new InitiativeBarController.Entry(actorId, init)); } catch { }
            }
        }

        // Portrait → runtime.portrait
        if (kChanged == null || kChanged == K(SheetKeys.Portrait))
        {
            // Preferuj pole DTO; jeśli puste, spróbuj z mapy sheetValues po znormalizowanym kluczu
            var portraitRel = !string.IsNullOrWhiteSpace(dto.portraitPath)
                ? dto.portraitPath
                : ReadSSOTValue(dto, SheetKeys.Portrait);

            if (!string.IsNullOrWhiteSpace(portraitRel))
            {
                var abs = TempActorIO.TempAbsPath(actorId, portraitRel);
                var spr = TempActorIO.LoadSpriteFromFile(abs);
                if (spr) rt.portrait = spr;
            }
        }

        // SheetsFolder → runtime.sheetResourceFolder (cache pod edytory/UI bez sinka)
        if (kChanged == null || kChanged == K(SheetKeys.SheetsFolder))
        {
            var folder = !string.IsNullOrWhiteSpace(dto.sheetResourceFolder)
                ? dto.sheetResourceFolder
                : ReadSSOTValue(dto, SheetKeys.SheetsFolder);

            if (!string.IsNullOrWhiteSpace(folder))
                rt.sheetResourceFolder = folder;
        }

#if UNITY_EDITOR
        LogV($"[Bridge] HydrateRuntimeFromSSOT actor='{actorId}' changed='{changedKey ?? "<all>"}' " +
             $"portrait={(string.IsNullOrWhiteSpace(dto.portraitPath) ? "<none>" : dto.portraitPath)} " +
             $"sheetsFolder={(string.IsNullOrWhiteSpace(dto.sheetResourceFolder) ? "<none>" : dto.sheetResourceFolder)}");
#endif
        // Uwaga: HP/MaxHP/Init/Portrait/SheetsFolder są ustawiane tutaj na bazie SSOT (hydration).
    }
    static string ReadSSOTValue(ActorDTO dto, string key)
    {
        if (dto == null) return null;
        var kn = SheetKeys.Normalize(key);
        if (dto.sheetValues != null)
        {
            // jednolity odczyt niezależnie od wielkości liter/aliasów
            foreach (var kv in dto.sheetValues)
                if (SheetKeys.Normalize(kv.Key) == kn)
                    return kv.Value;
        }
        // prymitywy w DTO jako fallback
        if (ActorKeyMapper.TryReadPrimitive(dto, kn, out var pv))
            return pv;
        return null;
    }
}