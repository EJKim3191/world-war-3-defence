using UnityEngine;

namespace WW3D
{
    public class Projectile : MonoBehaviour
    {
        const float Speed = 20f;
        static readonly Vector3 AimOffset = new Vector3(0, 0.4f, 0);
        static readonly Color Bullet = new Color(1f, 0.95f, 0.5f);
        static readonly Color Shell = new Color(1f, 0.5f, 0.1f);
        static readonly Color Rocket = new Color(0.9f, 0.6f, 1f);

        Enemy target;
        int targetId;
        Vector3 aim;
        float damage, splash;
        bool antiArmor;

        public static Projectile Create(Transform parent)
        {
            var go = Shapes.Prim(PrimitiveType.Sphere, "Projectile", parent, Bullet, Vector3.zero, Vector3.one * 0.15f, false);
            var p = go.AddComponent<Projectile>();
            go.SetActive(false);
            return p;
        }

        public void Init(Vector3 from, Enemy t, float dmg, float splashRadius, bool anti)
        {
            transform.position = from;
            target = t;
            targetId = t.SpawnId;
            aim = t.transform.position + AimOffset;
            damage = dmg;
            splash = splashRadius;
            antiArmor = anti;
            transform.localScale = Vector3.one * (splash > 0 ? 0.3f : 0.15f);
            Shapes.SetColor(gameObject, splash > 0 ? Shell : anti ? Rocket : Bullet);
            gameObject.SetActive(true);
        }

        bool TargetValid => target != null && target.Alive && target.SpawnId == targetId;

        void Update()
        {
            if (!GameManager.I.Playing) return;
            if (TargetValid) aim = target.transform.position + AimOffset;
            transform.position = Vector3.MoveTowards(transform.position, aim, Speed * Time.deltaTime);
            if ((transform.position - aim).sqrMagnitude > 0.01f) return;

            if (splash > 0f) GameManager.I.Splash(aim, splash, damage, antiArmor);
            else if (TargetValid) target.TakeDamage(damage, antiArmor);
            GameManager.I.Release(this);
        }
    }
}
