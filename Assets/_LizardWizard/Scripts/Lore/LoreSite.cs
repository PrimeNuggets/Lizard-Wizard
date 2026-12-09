using UnityEngine;

public sealed class LoreSite : MonoBehaviour
{
    private const string FoundKey = "lore.found"; //-- saved count of lore read, the lore achievements check it
    private const float ReadRange = 7f;

    [SerializeField] private Transform prompt;
    [SerializeField, Tooltip("Lore pieces from Data/Lore. Each copy of this prop on the map shows the next one")] private LoreEntry[] entries;
    private int entry;

    private LoreEntry Current => entries != null && entry < entries.Length ? entries[entry] : null;

    //-- terrain gen numbers each copy so they all show a different lore piece
    public void SetEntry(int index) => entry = index;

    private void Start()
    {
        if (prompt == null || Current == null) return; //-- extra copies have no lore, so no "?"
        WorldHintFloater.Attach(prompt.gameObject, null, "?", "Player/Interact", maxRange: ReadRange, offset: 0f);
    }

    //-- https://discussions.unity.com/t/clean-est-way-to-find-nearest-object-of-many-c/409917
    public static void ReadNearest(Vector3 position)
    {
        if (Dialogue.inDialogue) //-- pressing interact again closes it
        {
            FindAnyObjectByType<Dialogue>()?.CloseInscription();
            return;
        }

        LoreSite nearest = null;
        float distance = ReadRange * ReadRange;
        foreach (var site in FindObjectsByType<LoreSite>(FindObjectsSortMode.None))
        {
            if (site.prompt == null || site.Current == null) continue;
            float squared = (site.prompt.position - position).sqrMagnitude;
            if (squared > distance) continue;
            nearest = site;
            distance = squared;
        }
        if (nearest == null) return;

        LoreEntry lore = nearest.Current;
        var dialogue = FindAnyObjectByType<Dialogue>(FindObjectsInactive.Include);
        if (dialogue == null || !dialogue.ShowInscription(lore.inscription)) return;

        //-- only new lore pieces count toward the achievements
        string readKey = $"lore.read.{lore.name}";
        if (PlayerPrefs.HasKey(readKey)) return;
        PlayerPrefs.SetInt(readKey, 1);
        PlayerPrefs.SetInt(FoundKey, PlayerPrefs.GetInt(FoundKey) + 1);
        PlayerPrefs.Save();
        RestoreProgress();
    }

    //-- load the saved count so progress carries over after a restart
    public static void RestoreProgress() => Scoring.SetValue(FoundKey, PlayerPrefs.GetInt(FoundKey));
}
