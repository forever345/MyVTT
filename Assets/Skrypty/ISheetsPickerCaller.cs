using UnityEngine;

public interface ISheetsPickerCaller
{
    // ju¿ masz:
    void SetSheets(Sprite[] pages, string resourceFolder /* = null */);

    // DODAJ to:
    Sprite[] GetCurrentSheets();
}
