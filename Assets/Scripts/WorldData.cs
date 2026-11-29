using System.Collections.Generic;
using UnityEngine;

namespace WW3D
{
    public struct Country
    {
        public string name;
        public Vector2 pos;   // position on the stylised world map (world units)
        public int power;     // military strength 1-5: battle length and enemy HP
    }

    /// <summary>Static world map: countries and which ones border each other (sea links included).</summary>
    public static class WorldData
    {
        public static readonly Country[] Countries =
        {
            C("미국", -6.5f, 1.8f, 5), C("캐나다", -6.5f, 3.6f, 2), C("멕시코", -6.8f, 0.2f, 2),
            C("브라질", -3.8f, -1.2f, 3), C("아르헨티나", -4.4f, -3.3f, 2),
            C("영국", -1.6f, 3.4f, 3), C("프랑스", -1.2f, 2.2f, 3), C("독일", -0.1f, 3.0f, 3),
            C("폴란드", 1.0f, 3.6f, 2), C("이탈리아", 0.3f, 1.7f, 3),
            C("나이지리아", -0.4f, -0.6f, 2), C("이집트", 1.3f, 0.6f, 2), C("남아공", 0.8f, -3.0f, 2),
            C("튀르키예", 1.9f, 1.9f, 3), C("사우디", 2.4f, 0.1f, 2), C("이란", 3.3f, 1.2f, 3),
            C("러시아", 3.8f, 3.9f, 5), C("몽골", 5.3f, 3.0f, 1), C("중국", 5.0f, 1.6f, 5),
            C("인도", 3.9f, -0.2f, 4), C("베트남", 5.6f, 0.0f, 2), C("인도네시아", 6.3f, -1.6f, 2),
            C("호주", 7.3f, -3.2f, 2), C("대한민국", 6.6f, 2.0f, 3), C("일본", 7.6f, 2.6f, 4),
        };

        static readonly string[,] Links =
        {
            { "미국", "캐나다" }, { "미국", "멕시코" }, { "미국", "러시아" },
            { "캐나다", "영국" }, { "멕시코", "브라질" }, { "브라질", "아르헨티나" }, { "브라질", "나이지리아" },
            { "영국", "프랑스" }, { "영국", "독일" }, { "프랑스", "독일" }, { "프랑스", "이탈리아" },
            { "독일", "폴란드" }, { "독일", "이탈리아" }, { "폴란드", "러시아" },
            { "이탈리아", "튀르키예" }, { "이탈리아", "이집트" },
            { "나이지리아", "이집트" }, { "나이지리아", "남아공" }, { "남아공", "호주" },
            { "이집트", "사우디" }, { "이집트", "튀르키예" },
            { "튀르키예", "사우디" }, { "튀르키예", "이란" }, { "튀르키예", "러시아" },
            { "사우디", "이란" }, { "이란", "인도" },
            { "러시아", "몽골" }, { "러시아", "중국" }, { "러시아", "대한민국" }, { "러시아", "일본" },
            { "몽골", "중국" }, { "중국", "인도" }, { "중국", "베트남" }, { "중국", "대한민국" }, { "중국", "일본" },
            { "인도", "베트남" }, { "베트남", "인도네시아" }, { "인도네시아", "호주" },
            { "대한민국", "일본" },
        };

        public static readonly List<int>[] Neighbors;
        public static readonly int StartCountry;

        static WorldData()
        {
            Neighbors = new List<int>[Countries.Length];
            for (int i = 0; i < Neighbors.Length; i++) Neighbors[i] = new List<int>();
            for (int k = 0; k < Links.GetLength(0); k++)
            {
                int a = IndexOf(Links[k, 0]), b = IndexOf(Links[k, 1]);
                if (a < 0 || b < 0) { Debug.LogError($"Unknown country in link {Links[k, 0]}-{Links[k, 1]}"); continue; }
                Neighbors[a].Add(b);
                Neighbors[b].Add(a);
            }
            StartCountry = IndexOf("대한민국");
        }

        public static int IndexOf(string name)
        {
            for (int i = 0; i < Countries.Length; i++)
                if (Countries[i].name == name) return i;
            return -1;
        }

        static Country C(string name, float x, float y, int power) =>
            new Country { name = name, pos = new Vector2(x, y), power = power };
    }
}
