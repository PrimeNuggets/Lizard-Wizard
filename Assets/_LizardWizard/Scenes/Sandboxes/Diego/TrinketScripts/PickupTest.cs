using Unity.Collections.Tests.CoreCLR.TestJobs;
using UnityEngine;

public class PickupTest : MonoBehaviour
{
    public TrinketDefinition trinket;

    [Min(1)]
    public int amount = 1;

    [System.NonSerialized]
    public bool collected;
}
