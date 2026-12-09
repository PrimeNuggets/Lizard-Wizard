using UnityEngine;

//-- picks one of the beetle body materials at random so the critters don't all look the same
public class BeetleSkin : MonoBehaviour
{
    [SerializeField] private SkinnedMeshRenderer body;
    [SerializeField] private Material[] skins;

    private void Start()
    {
        if (body == null || skins == null || skins.Length == 0) return;
        Material[] mats = body.sharedMaterials;
        mats[0] = skins[Random.Range(0, skins.Length)];
        body.sharedMaterials = mats;
    }
}
