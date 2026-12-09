using UnityEngine;

//-- one lore piece, kept in Data/Lore so the text can be edited without opening the prop prefabs
//-- https://discussions.unity.com/t/best-way-to-make-an-in-game-item-database/938736
[CreateAssetMenu(fileName = "Lore Entry", menuName = "Scriptable Objects/Lore Entry")]
public class LoreEntry : ScriptableObject
{
    [TextArea] public string inscription;
}
