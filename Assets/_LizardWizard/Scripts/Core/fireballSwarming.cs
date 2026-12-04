using UnityEngine;

public class fireballSwarming : MonoBehaviour
{
    private Transform targetTransform;
    private CharacterController characterController;
    public float speed;
    public float turnspeed;
    public float repulsionforce;
    private Vector3 repulsionVec;

    public float lifetime;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        lifetime = 20f;
        characterController = gameObject.GetComponent<CharacterController>();
        targetTransform = GameObject.FindGameObjectsWithTag("Player")[0].transform;
    }

    // Update is called once per frame
    void Update()
    {
        repulsionVec = Vector3.zero;
        foreach (GameObject fireball in GameObject.FindGameObjectsWithTag("Fireball"))
        {

            if (fireball != gameObject)
            {
                repulsionVec += (gameObject.transform.position - fireball.transform.position).normalized * repulsionforce / (gameObject.transform.position - fireball.transform.position).magnitude;
            }
        }
        Debug.Log(repulsionVec);
        gameObject.transform.rotation = Quaternion.RotateTowards(gameObject.transform.rotation, Quaternion.LookRotation(targetTransform.position - gameObject.transform.position), turnspeed);
        characterController.Move((repulsionVec + (characterController.transform.forward * speed)) * Time.deltaTime);

        lifetime -= Time.deltaTime;
        if (lifetime < 0f)
        {
            Destroy(gameObject);
        }
    }

    //-- pops when it runs into the lizard. the hitbox is a bit bigger so the damage already went through
    void OnControllerColliderHit(ControllerColliderHit hit)
    {
        if (hit.transform == targetTransform) Destroy(gameObject);
    }
}
