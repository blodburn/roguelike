using System;

namespace Enemy
{
    public static class EnemyAttackArchetypeUtility
    {
        public static bool TryParseLoose(string value, out EnemyAttackArchetype archetype)
        {
            archetype = EnemyAttackArchetype.Melee;
            if (string.IsNullOrWhiteSpace(value))
                return false;

            string trimmed = value.Trim();
            if (Enum.TryParse(trimmed, true, out archetype))
                return true;

            switch (trimmed)
            {
                case "근접":
                case "잡몹":
                case "물량":
                case "정예":
                case "보스":
                case "반사":
                case "자폭":
                case "기믹":
                case "부위":
                case "패턴":
                case "각성":
                case "분열":
                case "보너스":
                case "이벤트":
                    archetype = EnemyAttackArchetype.Melee;
                    return true;

                case "돌진":
                case "방어":
                case "탱커":
                case "강타":
                case "넉백":
                    archetype = EnemyAttackArchetype.Defensive;
                    return true;

                case "민첩":
                case "추격":
                case "은신":
                case "잠복":
                case "기습":
                case "회피":
                case "분신":
                case "도벽":
                case "유인":
                    archetype = EnemyAttackArchetype.Agile;
                    return true;

                case "원거리":
                case "마법":
                case "비행":
                case "함정":
                case "소환":
                case "오브젝트":
                case "특수":
                case "장판":
                case "독":
                case "속박":
                case "디버프":
                case "광역":
                case "힐러":
                case "회복":
                case "매혹":
                case "촉수":
                case "환경":
                case "하단":
                case "흡혈":
                case "둔화":
                    archetype = EnemyAttackArchetype.Ranged;
                    return true;
            }

            return false;
        }

        public static EnemyAttackArchetype ParseOrDefault(string value, EnemyAttackArchetype fallback = EnemyAttackArchetype.Melee)
        {
            return TryParseLoose(value, out EnemyAttackArchetype archetype) ? archetype : fallback;
        }

        public static string NormalizeTypeString(string value, EnemyAttackArchetype fallback = EnemyAttackArchetype.Melee)
        {
            return ParseOrDefault(value, fallback).ToString();
        }
    }
}
