using UnityEngine;

namespace WW3D
{
    public class Enemy : MonoBehaviour
    {
        public float MaxHp { get; private set; }
        public float Hp { get; private set; }
        public bool Armored { get; private set; }
        public bool Boss { get; private set; }
        /// <summary>Changes on every spawn so projectiles can tell a recycled enemy apart.</summary>
        public int SpawnId { get; private set; }
        /// <summary>Damage dealt to the city on arrival.</summary>
        public int CapitalDamage { get; private set; }
        public bool Alive => Hp > 0f && gameObject.activeSelf;

        static readonly Color InfantryColor = new Color(0.8f, 0.25f, 0.22f);
        static readonly Color TankColor = new Color(0.45f, 0.12f, 0.12f);
        static readonly Color BossColor = new Color(0.2f, 0.05f, 0.05f);

        float speed;
        Vector3[] path;
        int waypoint;
        Vector3 offset; // keeps a squad spread out across the road
        GameObject soldier, tank;
        Transform hpBar, hpFill;
        static Transform camT;

        public static Enemy Create(Transform parent)
        {
            var go = new GameObject("Enemy");
            go.transform.SetParent(parent, false);
            var e = go.AddComponent<Enemy>();
            var t = go.transform;
            e.soldier = Shapes.Prim(PrimitiveType.Capsule, "Soldier", t, InfantryColor, new Vector3(0, 0.35f, 0), new Vector3(0.3f, 0.35f, 0.3f));
            e.tank = new GameObject("Tank");
            e.tank.transform.SetParent(t, false);
            Shapes.Prim(PrimitiveType.Cube, "Hull", e.tank.transform, TankColor, new Vector3(0, 0.2f, 0), new Vector3(0.6f, 0.3f, 0.9f));
            Shapes.Prim(PrimitiveType.Cube, "Turret", e.tank.transform, TankColor, new Vector3(0, 0.45f, -0.05f), new Vector3(0.4f, 0.2f, 0.45f));
            Shapes.Prim(PrimitiveType.Cube, "Gun", e.tank.transform, TankColor, new Vector3(0, 0.45f, 0.4f), new Vector3(0.08f, 0.08f, 0.6f));
            e.hpBar = new GameObject("HpBar").transform;
            e.hpBar.SetParent(t, false);
            e.hpBar.localPosition = new Vector3(0, 1.0f, 0);
            Shapes.Prim(PrimitiveType.Cube, "HpBg", e.hpBar, Color.black, Vector3.zero, new Vector3(0.7f, 0.08f, 0.02f), false);
            e.hpFill = Shapes.Prim(PrimitiveType.Cube, "HpFill", e.hpBar, new Color(0.3f, 1f, 0.3f), new Vector3(0, 0, -0.02f), new Vector3(0.7f, 0.08f, 0.02f), false).transform;
            go.SetActive(false);
            return e;
        }

        public void Init(Vector3[] lane, Vector3 spread, float hp, float moveSpeed, bool armored, bool boss, int spawnId)
        {
            path = lane;
            offset = spread;
            waypoint = 1;
            transform.position = lane[0] + offset;
            MaxHp = Hp = hp;
            speed = moveSpeed;
            Armored = armored;
            Boss = boss;
            SpawnId = spawnId;
            CapitalDamage = boss ? 30 : armored ? 3 : 1;
            soldier.SetActive(!armored);
            tank.SetActive(armored);
            foreach (Transform part in tank.transform) Shapes.SetColor(part.gameObject, boss ? BossColor : TankColor);
            float size = boss ? 2f : 1f;
            transform.localScale = new Vector3(size, size, size);
            Vector3 dir = lane[1] - lane[0];
            dir.y = 0;
            if (dir.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(dir);
            UpdateBar();
            gameObject.SetActive(true);
        }

        void Update()
        {
            if (!GameManager.I.Playing) return;
            var terrain = GameManager.I.Terrain;
            bool last = waypoint == path.Length - 1;
            Vector3 target = path[waypoint] + (last ? Vector3.zero : offset); // converge on the city
            Vector3 pos = transform.position;
            pos.y = 0f;
            target.y = 0f;
            Vector3 next = Vector3.MoveTowards(pos, target, speed * terrain.SpeedMul(pos) * Time.deltaTime);
            Vector3 step = next - pos;
            if (step.sqrMagnitude > 1e-6f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(step), 0.2f);
            next.y = terrain.WalkHeight(next);
            transform.position = next;

            if (!last && (next - new Vector3(target.x, next.y, target.z)).sqrMagnitude < 0.04f) waypoint++;
            Vector3 toCity = next - BattleTerrain.CityPos;
            toCity.y = 0f;
            if (toCity.sqrMagnitude <= GameConfig.CapitalRadius * GameConfig.CapitalRadius)
                GameManager.I.OnEnemyReachedCapital(this);
        }

        void LateUpdate()
        {
            // Keep the health bar facing the camera regardless of the enemy's heading.
            if (camT == null && Camera.main != null) camT = Camera.main.transform;
            if (camT != null) hpBar.rotation = camT.rotation;
        }

        public void TakeDamage(float dmg, bool antiArmor)
        {
            if (!Alive) return;
            if (Armored) dmg *= antiArmor ? 2f : 0.5f;
            Hp -= dmg;
            UpdateBar();
            if (Hp <= 0f) GameManager.I.OnEnemyKilled(this);
        }

        void UpdateBar()
        {
            float r = Mathf.Clamp01(Hp / MaxHp);
            hpFill.localScale = new Vector3(0.7f * r, 0.08f, 0.02f);
            hpFill.localPosition = new Vector3(-0.35f * (1f - r), 0, -0.02f);
        }
    }
}
