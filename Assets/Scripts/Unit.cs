using UnityEngine;

namespace WW3D
{
    public class Unit : MonoBehaviour
    {
        public UnitType Type { get; private set; }
        public int Tier { get; private set; }
        /// <summary>Where projectiles leave from.</summary>
        public Vector3 Muzzle => transform.position + Vector3.up * 0.8f;

        float range, cooldown, timer;

        public static Unit Create(Transform parent, UnitType type, int tier, Vector3 pos, bool onHill)
        {
            var go = new GameObject($"Unit_{type}_{tier}");
            go.transform.SetParent(parent, false);
            var t = go.transform;
            Color body = GameConfig.Units[(int)type].color;
            float h = 0.5f + 0.15f * tier;

            Shapes.Prim(PrimitiveType.Cylinder, "Base", t, GameConfig.TierColors[tier], new Vector3(0, 0.04f, 0), new Vector3(1.1f, 0.04f, 1.1f));
            switch (type)
            {
                case UnitType.Rifleman:
                    Shapes.Prim(PrimitiveType.Capsule, "Body", t, body, new Vector3(0, h * 0.5f + 0.1f, 0), new Vector3(0.35f, h * 0.5f, 0.35f));
                    break;
                case UnitType.MachineGunner:
                    Shapes.Prim(PrimitiveType.Cube, "Body", t, body, new Vector3(0, h * 0.4f + 0.1f, 0), new Vector3(0.55f, h * 0.8f, 0.55f));
                    Shapes.Prim(PrimitiveType.Cube, "Barrel", t, Color.gray, new Vector3(0, h * 0.7f, 0.4f), new Vector3(0.1f, 0.1f, 0.5f));
                    break;
                case UnitType.Sniper:
                    Shapes.Prim(PrimitiveType.Cylinder, "Tower", t, body, new Vector3(0, h * 0.8f + 0.1f, 0), new Vector3(0.3f, h * 0.8f, 0.3f));
                    break;
                case UnitType.Mortar:
                    Shapes.Prim(PrimitiveType.Cylinder, "Tube", t, body, new Vector3(0, h * 0.35f + 0.1f, 0), new Vector3(0.6f, h * 0.35f, 0.6f));
                    break;
                default: // AntiTank
                    Shapes.Prim(PrimitiveType.Cube, "Body", t, body, new Vector3(0, h * 0.3f + 0.1f, 0), new Vector3(0.6f, h * 0.6f, 0.6f));
                    Shapes.Prim(PrimitiveType.Cube, "Launcher", t, Color.gray, new Vector3(0, h * 0.6f + 0.1f, 0.25f), new Vector3(0.18f, 0.18f, 0.8f));
                    break;
            }

            var u = go.AddComponent<Unit>();
            u.Type = type;
            u.Tier = tier;
            u.cooldown = GameConfig.Cooldown(type, tier);
            u.timer = Random.Range(0f, u.cooldown); // desync volleys
            u.Place(pos, onHill);
            return u;
        }

        public void Place(Vector3 slot, bool onHill)
        {
            transform.position = slot + Vector3.up * (onHill ? 0.5f : 0f);
            range = GameConfig.Range(Type, Tier) * (onHill ? BattleTerrain.HillRangeMul : 1f);
        }

        void Update()
        {
            if (!GameManager.I.Playing) return;
            timer -= Time.deltaTime;
            if (timer > 0f) return;
            var target = GameManager.I.FindTarget(transform.position, range);
            if (target == null) { timer = 0f; return; }
            Vector3 d = target.transform.position - transform.position;
            d.y = 0;
            if (d.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(d);
            GameManager.I.Fire(this, target);
            timer = cooldown;
        }
    }
}
