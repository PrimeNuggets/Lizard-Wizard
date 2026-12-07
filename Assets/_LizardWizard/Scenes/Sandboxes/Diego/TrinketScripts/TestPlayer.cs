using UnityEngine;
using UnityEngine.InputSystem;

public class TestPlayer : MonoBehaviour
{
    [SerializeField] private float moveSpeed = 5f;

    private TrinketInventory inventory;

    private void Awake()
    {
        inventory = GetComponent<TrinketInventory>();
    }

    private void Update()
    {
        if (Keyboard.current == null)
        {
            return;
        }

        Vector3 movement = Vector3.zero;

        if (Keyboard.current.wKey.isPressed)
        {
            movement += transform.forward;
        }

        if (Keyboard.current.sKey.isPressed)
        {
            movement -= transform.forward;
        }

        if (Keyboard.current.aKey.isPressed)
        {
            movement -= transform.right;
        }

        if (Keyboard.current.dKey.isPressed)
        {
            movement += transform.right;
        }

        // Keep movement horizontal and prevent faster diagonal movement.
        movement.y = 0f;

        transform.position +=
            movement.normalized * moveSpeed * Time.deltaTime;
    }

    private void OnTriggerEnter(Collider other)
    {
        PickupTest pickup = other.GetComponentInParent<PickupTest>();

        pickup.collected = true;

        inventory.AddToInventory(pickup.trinket, pickup.amount);

        Debug.Log(
            $"Inventory object: {inventory.gameObject.name}, " +
            $"Slots: {inventory.playerTrinkets.Count}, " +
            $"Trinket: {pickup.trinket.name}, " +
            $"Amount: {pickup.amount}",
            inventory
        );

        pickup.gameObject.SetActive(false);
        Destroy(pickup.gameObject);
    }
}
