using System.Collections.Generic;
using TUNING;
using UnityEngine;

namespace MultiDockController
{
    /// <summary>
    /// #15 新食物「三角饭团 / Rice Ball」：三角形的米团，中间一片绿叶菜。在寿司台上做，是全息投影（#9）的食物。
    ///
    /// - 物品定义（这个类）：游戏会自动发现 mod 里的 IEntityConfig，一直注册，这样存档里已有的饭团不会出错。
    /// - 配方：只在「全息投影」开关打开时加到寿司台（见 RiceBall.AddRecipe）。
    /// - 外观：还没有自己的美术，先借用握寿司的外观（Anim 常量），以后换成自己的 kanim 只改这一行。
    /// </summary>
    public sealed class RiceBallConfig : IEntityConfig
    {
        public const string ID = "RiceBall";

        /// <summary>【占位】借用握寿司的外观。</summary>
        public const string Anim = "nigiri_kanim";

        /// <summary>每份热量（游戏内部单位：千卡 × 1000）。</summary>
        public const float CaloriesPerUnit = 2400f * 1000f;

        /// <summary>品质（握寿司 5、寿司卷 4）。</summary>
        public const int Quality = 3;

        /// <summary>变质时间：8 个周期。</summary>
        public const float SpoilSeconds = 8f * 600f;

        private static EdiblesManager.FoodInfo foodInfo;

        public GameObject CreatePrefab()
        {
            MdcStrings.EnsureLanguage();
            RiceBall.RegisterStrings();
            if (foodInfo == null)
            {
                // FoodInfo 构造时会读 STRINGS.ITEMS.FOOD.RICEBALL.*，并自己登记进 EdiblesManager，所以放在登记文字之后。
                foodInfo = new EdiblesManager.FoodInfo(ID, CaloriesPerUnit, Quality, 255.15f, 277.15f, SpoilSeconds, can_rot: true);
            }
            GameObject go = EntityTemplates.CreateLooseEntity(ID, MdcStrings.RICEBALL.NAME, MdcStrings.RICEBALL.DESC, 1f,
                unitMass: false, Assets.GetAnim(Anim), "object", Grid.SceneLayer.Front,
                EntityTemplates.CollisionShape.RECTANGLE, 0.9f, 0.8f, isPickupable: true);
            return EntityTemplates.ExtendEntityToFood(go, foodInfo);
        }

        /// <summary>
        /// IEntityConfig 里这个方法有默认实现，但 net48 不支持接口默认实现，必须自己写一个。
        /// null = 不限 DLC（物品本身不限；配方挂在寿司台上，没有寿司台的 DLC 自然做不出来）。
        /// </summary>
        public string[] GetDlcIds() => null;

        public void OnPrefabInit(GameObject inst)
        {
        }

        public void OnSpawn(GameObject inst)
        {
        }
    }

    internal static class RiceBall
    {
        private const string Fabricator = "SushiBar";

        /// <summary>配方原料：米虱糕 × 1 + 海生菜 × 1。</summary>
        private static readonly (string id, float amount)[] Ingredients =
        {
            ("BasicPlantBar", 1f), // 米虱糕
            ("Lettuce", 1f),       // 海生菜
        };

        private static bool stringsRegistered;

        /// <summary>游戏按 STRINGS.ITEMS.FOOD.&lt;ID&gt;.* 找食物的名字和描述（食物数据、百科、配方界面都用）。</summary>
        public static void RegisterStrings()
        {
            if (stringsRegistered)
            {
                return;
            }
            stringsRegistered = true;
            string key = "STRINGS.ITEMS.FOOD." + RiceBallConfig.ID.ToUpperInvariant() + ".";
            Strings.Add(key + "NAME", MdcStrings.RICEBALL.NAME);
            Strings.Add(key + "DESC", MdcStrings.RICEBALL.DESC);
            Strings.Add(key + "RECIPEDESC", MdcStrings.RICEBALL.RECIPEDESC);
        }

        /// <summary>寿司台建立配方时追加一条（只在全息开关打开时）。</summary>
        public static void AddRecipe()
        {
            if (!HologramOperator.Enabled)
            {
                return;
            }
            RegisterStrings();
            List<ComplexRecipe.RecipeElement> inputs = new List<ComplexRecipe.RecipeElement>();
            foreach ((string id, float amount) in Ingredients)
            {
                inputs.Add(new ComplexRecipe.RecipeElement(id, amount));
            }
            ComplexRecipe.RecipeElement[] input = inputs.ToArray();
            ComplexRecipe.RecipeElement[] output =
            {
                new ComplexRecipe.RecipeElement(RiceBallConfig.ID, 1f, ComplexRecipe.RecipeElement.TemperatureOperation.AverageTemperature),
            };
            new ComplexRecipe(ComplexRecipeManager.MakeRecipeID(Fabricator, input, output), input, output)
            {
                time = FOOD.RECIPES.STANDARD_COOK_TIME,
                description = MdcStrings.RICEBALL.RECIPEDESC,
                nameDisplay = ComplexRecipe.RecipeNameDisplay.Result,
                fabricators = new List<Tag> { Fabricator },
                sortOrder = 10,
            };
        }
    }
}
