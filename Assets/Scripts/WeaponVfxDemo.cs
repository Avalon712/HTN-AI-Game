using UnityEngine;
using UnityEngine.VFX;

public class WeaponVfxDemo : MonoBehaviour
{
    public float bulletSpeed = 16f;
    public float bulletDistance = 14f;
    public float fragInterval = 2.4f;
    public float smokeInterval = 9f;

    Transform bullet;
    Vector3 bulletStart;
    VisualEffect frag;
    VisualEffect smoke;
    float fragTimer;
    float smokeTimer;

    void Awake()
    {
        bullet = transform.Find("Bullet");
        if (bullet != null)
            bulletStart = bullet.position;

        var fragTransform = transform.Find("FragGrenade/ExplosionEffect");
        if (fragTransform != null)
            frag = fragTransform.GetComponent<VisualEffect>();

        var smokeTransform = transform.Find("SmokeGrenade/SmokeEffect");
        if (smokeTransform != null)
            smoke = smokeTransform.GetComponent<VisualEffect>();
    }

    void Update()
    {
        if (bullet != null)
        {
            float distance = Mathf.Repeat(Time.time * bulletSpeed, bulletDistance);
            bullet.position = bulletStart + bullet.forward * distance;
        }

        fragTimer += Time.deltaTime;
        if (frag != null && fragTimer >= fragInterval)
        {
            fragTimer = 0f;
            frag.Reinit();
            frag.Play();
        }

        smokeTimer += Time.deltaTime;
        if (smoke != null && smokeTimer >= smokeInterval)
        {
            smokeTimer = 0f;
            smoke.Reinit();
            smoke.Play();
        }
    }
}
