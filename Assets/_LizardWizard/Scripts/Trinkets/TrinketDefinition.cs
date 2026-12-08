using NUnit.Framework;
using UnityEngine;

[CreateAssetMenu(fileName = "New Trinket", menuName = "Scriptable Objects/Trinkets")]
public class TrinketDefinition : ScriptableObject
{
    public enum TrinketType
    {
        Movement,
        Water,
        Combat,
    }

    public Sprite trinketIcon;
    public GameObject prefab;
    [LabelOverride("Internal Name")] public string internalName;
    [LabelOverride("Trinket Name")] public string trinketID;
    [LabelOverride("Trinket Type")] public TrinketType trinketType;
    [TextArea] public string abilityText;

    public void Initialize()
    {
        SpriteRenderer renderer = prefab.GetComponent<SpriteRenderer>();
        renderer.sprite = trinketIcon;
    }
}
