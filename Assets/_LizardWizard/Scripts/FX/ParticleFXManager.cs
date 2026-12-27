using System.Linq;
using Unity.VisualScripting;
using System.Collections;
using UnityEngine;
using static AttackCollider;
using static Entity;
using static Aspect;

public class ParticleFXManager : MonoBehaviour
{
    [SerializeField] public ParticleSystem basicHitTestFX;
    //private Vector3 particleSpawnRegion;
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        
    }

    // Update is called once per frame
    void Update()
    {
        
    }

    public void HitFXSpawn(Vector3 spawnPoint)
    {
        basicHitTestFX.transform.position = spawnPoint;
        basicHitTestFX.Play();
        /*
        basicHitTestFX = Resources.Load<ParticleSystem>("Assets/_LizardWizard/Art/VFX/TestHitFX");
        GameObject particleFXPrefab = Resources.Load<GameObject>("Assets/_LizardWizard/Art/VFX/TestHitFX");

        if (basicHitTestFX != null)
        {
            Debug.Log("Particle Spawned");
            ParticleSystem hitParticleSpawnAtPoint = Instantiate(basicHitTestFX, spawnPoint, Quaternion.identity);
            GameObject particleInstance = Instantiate(particleFXPrefab, spawnPoint, Quaternion.identity);
            ParticleSystem spawnParticleFromGamObj = particleInstance.GetComponent<ParticleSystem>();
            hitParticleSpawnAtPoint.Play();
            spawnParticleFromGamObj.Play();
        }
        else
        {
            Debug.Log("prefab not located in folder");
        }
        */
    }
}
