using System.Collections.Generic;
using UnityEngine;

namespace WW3D
{
    /// <summary>
    /// World-conquest layer. Click a country next to your territory to invade it; the invasion is a siege
    /// battle where you hold the captured city against counterattacks from that country's other hostile
    /// neighbours. Win and the country becomes yours; lose and the enemy takes back one of your border countries.
    /// Campaign state is plain data (owned[]) so it can later be shared between co-op players.
    /// </summary>
    public class CampaignManager : MonoBehaviour
    {
        const float GuiRefHeight = 720f;
        static readonly Color Ocean = new Color(0.08f, 0.12f, 0.2f);
        static readonly Color OwnedColor = new Color(0.3f, 0.6f, 1f);
        static readonly Color TargetColor = new Color(1f, 0.45f, 0.2f);
        static readonly Color OtherColor = new Color(0.45f, 0.4f, 0.4f);

        GameManager battle;
        Camera cam;
        GameObject mapRoot;
        SpriteRenderer[] nodes;
        bool[] owned;
        int attacking = -1;
        string message = "";
        float messageTimer;
        GUIStyle titleStyle, nameStyle, bigStyle, buttonStyle;

        Country[] Countries => WorldData.Countries;

        void Awake()
        {
            battle = new GameObject("GameManager").AddComponent<GameManager>();
            battle.BattleEnded += OnBattleEnded;
            cam = Camera.main;
            BuildMap();
            NewCampaign();
        }

        void NewCampaign()
        {
            owned = new bool[Countries.Length];
            owned[WorldData.StartCountry] = true;
            ShowMap();
            Toast($"{Countries[WorldData.StartCountry].name}에서 시작합니다. 주황색 나라를 클릭해 침공하세요.");
        }

        void BuildMap()
        {
            mapRoot = new GameObject("WorldMap");
            var links = new GameObject("Links").transform;
            links.SetParent(mapRoot.transform, false);
            for (int a = 0; a < Countries.Length; a++)
            foreach (int b in WorldData.Neighbors[a])
            {
                if (b < a) continue;
                Vector2 pa = Countries[a].pos, pb = Countries[b].pos;
                var sr = SpriteFactory.Create("Link", links, SpriteFactory.Square, new Color(1, 1, 1, 0.15f), -5,
                    (pa + pb) / 2f, new Vector3(Vector2.Distance(pa, pb), 0.05f, 1));
                sr.transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(pb.y - pa.y, pb.x - pa.x) * Mathf.Rad2Deg);
            }

            nodes = new SpriteRenderer[Countries.Length];
            for (int i = 0; i < Countries.Length; i++)
            {
                float size = 0.35f + 0.08f * Countries[i].power;
                nodes[i] = SpriteFactory.Create(Countries[i].name, mapRoot.transform, SpriteFactory.Circle, OtherColor, 0,
                    Countries[i].pos, new Vector3(size, size, 1));
            }
        }

        bool CanAttack(int i)
        {
            if (owned[i]) return false;
            foreach (int n in WorldData.Neighbors[i]) if (owned[n]) return true;
            return false;
        }

        int OwnedCount()
        {
            int c = 0;
            foreach (bool o in owned) if (o) c++;
            return c;
        }

        void Refresh()
        {
            for (int i = 0; i < nodes.Length; i++)
                nodes[i].color = owned[i] ? OwnedColor : CanAttack(i) ? TargetColor : OtherColor;
        }

        void ShowMap()
        {
            mapRoot.SetActive(true);
            cam.orthographic = true;
            cam.orthographicSize = 6.2f;
            cam.transform.rotation = Quaternion.identity;
            cam.transform.position = new Vector3(0, 0, -10);
            cam.backgroundColor = Ocean;
            RenderSettings.fog = false;
            Refresh();
        }

        // ---------------------------------------------------------------- invasion

        void Invade(int target)
        {
            attacking = target;
            var c = Countries[target];
            var setup = new BattleSetup
            {
                title = $"{c.name} 점령전",
                finalWave = 6 + 2 * c.power,            // 8 to 16 waves
                hpMul = 0.6f + 0.2f * c.power,
                bonusGold = Mathf.Min(300, 15 * (OwnedCount() - 1)), // more territory = faster development
                seed = target * 7919 + 17,                          // each country keeps its own map
                biome = BattleTerrain.BiomeOf(c.name),
            };

            // Counterattacks come from the target's neighbours that are still hostile.
            foreach (int n in WorldData.Neighbors[target])
            {
                if (owned[n]) continue;
                int dir = Direction(Countries[n].pos - c.pos);
                if (setup.fronts.Contains(dir)) continue;
                setup.fronts.Add(dir);
                setup.frontLabels.Add(Countries[n].name);
            }
            // The target's own army always fights back, from the side away from our territory.
            int from = -1;
            foreach (int n in WorldData.Neighbors[target]) if (owned[n]) { from = n; break; }
            int home = Direction(c.pos - Countries[from].pos);
            if (!setup.fronts.Contains(home))
            {
                setup.fronts.Insert(0, home);
                setup.frontLabels.Insert(0, $"{c.name} 잔존군");
            }

            mapRoot.SetActive(false);
            battle.StartBattle(setup);
        }

        /// <summary>0 north, 1 east, 2 west, 3 south (same order as the battle's front bars).</summary>
        static int Direction(Vector2 v) =>
            Mathf.Abs(v.x) >= Mathf.Abs(v.y) ? (v.x >= 0 ? 1 : 2) : (v.y >= 0 ? 0 : 3);

        void OnBattleEnded(bool won)
        {
            var target = Countries[attacking];
            if (won)
            {
                owned[attacking] = true;
                Toast($"{target.name} 점령! 영토 {OwnedCount()}/{Countries.Length}");
            }
            else
            {
                // Counterattack: lose one owned border country (never the starting capital).
                var candidates = new List<int>();
                foreach (int n in WorldData.Neighbors[attacking])
                    if (owned[n] && n != WorldData.StartCountry) candidates.Add(n);
                if (candidates.Count > 0)
                {
                    int lost = candidates[Random.Range(0, candidates.Count)];
                    owned[lost] = false;
                    Toast($"침공 실패. {target.name}의 반격으로 {Countries[lost].name}을(를) 잃었어요.");
                }
                else Toast($"침공 실패. {target.name} 방어선을 뚫지 못했어요.");
            }
            attacking = -1;
            ShowMap();
        }

        void Toast(string text)
        {
            message = text;
            messageTimer = 4f;
        }

        void Update() => messageTimer -= Time.deltaTime;

        // ---------------------------------------------------------------- UI

        void OnGUI()
        {
            if (battle.InBattle) return;
            Event e = Event.current;
            Vector2 rawMouse = e.mousePosition;
            float s = Screen.height / GuiRefHeight;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(s, s, 1));
            float w = Screen.width / s;
            EnsureStyles();

            for (int i = 0; i < Countries.Length; i++)
            {
                Vector3 sp = cam.WorldToScreenPoint(Countries[i].pos);
                float gx = sp.x / s, gy = (Screen.height - sp.y) / s;
                GUI.Label(new Rect(gx - 60, gy + 14, 120, 36),
                    $"{Countries[i].name}\n{new string('★', Countries[i].power)}", nameStyle);
            }

            GUI.Box(new Rect(0, 0, w, 44), GUIContent.none);
            GUI.Label(new Rect(16, 8, w - 32, 30),
                $"세계 정복     영토 {OwnedCount()}/{Countries.Length}     파랑: 내 영토   주황: 침공 가능   ★: 군사력", titleStyle);

            if (messageTimer > 0f) GUI.Label(new Rect(0, 54, w, 30), message, bigStyle);

            bool conquered = OwnedCount() == Countries.Length;
            if (conquered)
            {
                var box = new Rect(w / 2 - 200, GuiRefHeight / 2 - 90, 400, 180);
                GUI.Box(box, GUIContent.none);
                GUI.Label(new Rect(box.x, box.y + 25, box.width, 40), "세계 정복 완료!", bigStyle);
                if (GUI.Button(new Rect(box.x + 100, box.y + 100, 200, 52), "새 게임", buttonStyle)) NewCampaign();
                return;
            }

            if (e.type == EventType.MouseDown && e.button == 0)
            {
                Vector3 world = cam.ScreenToWorldPoint(new Vector3(rawMouse.x, Screen.height - rawMouse.y, 10f));
                int hit = -1;
                float best = 0.5f * 0.5f;
                for (int i = 0; i < Countries.Length; i++)
                {
                    float d = ((Vector2)world - Countries[i].pos).sqrMagnitude;
                    if (d < best) { best = d; hit = i; }
                }
                if (hit >= 0)
                {
                    if (CanAttack(hit)) Invade(hit);
                    else if (owned[hit]) Toast($"{Countries[hit].name}은(는) 이미 내 영토예요.");
                    else Toast("내 영토와 맞닿은 나라만 침공할 수 있어요.");
                    e.Use();
                }
            }
        }

        void EnsureStyles()
        {
            if (titleStyle != null) return;
            titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold };
            titleStyle.normal.textColor = Color.white;
            nameStyle = new GUIStyle(GUI.skin.label) { fontSize = 13, alignment = TextAnchor.UpperCenter, fontStyle = FontStyle.Bold };
            nameStyle.normal.textColor = new Color(0.9f, 0.9f, 0.9f);
            bigStyle = new GUIStyle(GUI.skin.label) { fontSize = 22, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            bigStyle.normal.textColor = new Color(1f, 0.95f, 0.6f);
            buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = 18, fontStyle = FontStyle.Bold };
        }
    }
}
