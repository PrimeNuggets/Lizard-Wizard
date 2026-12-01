using UnityEngine;

public class FireballSpawner : MonoBehaviour
{
    public GameObject fireball;
    public float timetospawn;
    public float time;// Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {

    }

    // Update is called once per frame
    void Update()
    {
        time -= Time.deltaTime;
        if (time < 0f)
        {
            time = timetospawn;
            for (int i = 0; i < 5; i++)
            {
                Instantiate(fireball, transform.position + Random.onUnitSphere, Quaternion.LookRotation(transform.position));
            }
        }
    }
}
