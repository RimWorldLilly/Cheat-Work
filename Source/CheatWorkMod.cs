using UnityEngine;
using Verse;

namespace Lilly.CheatWork
{
    public sealed class CheatWorkMod : Mod
    {
        private readonly CheatWorkSettings settings;
        private string remoteIngredientSearchRadiusBuffer = string.Empty;

        public static CheatWorkMod Instance { get; private set; }

        public CheatWorkMod(ModContentPack content) : base(content)
        {
            Instance = this;
            settings = GetSettings<CheatWorkSettings>();
            remoteIngredientSearchRadiusBuffer = settings.RemoteIngredientSearchRadius.ToString("0.##");
        }

        public override void DoSettingsWindowContents(Rect inRect)
        {
            Listing_Standard listing = new Listing_Standard();
            listing.Begin(inRect);

            listing.Label("즉시 작업 처리");
            listing.CheckboxLabeled("즉시 채굴 및 광맥 채굴", ref settings.InstantMining);
            listing.CheckboxLabeled("즉시 건물 해체", ref settings.InstantDeconstruction);
            listing.CheckboxLabeled("즉시 건물 수리", ref settings.InstantRepair);
            listing.CheckboxLabeled("즉시 바닥 및 기초 제거", ref settings.InstantFloorRemoval);
            listing.CheckboxLabeled("즉시 식물 제초", ref settings.InstantPlantCutting);
            listing.CheckboxLabeled("즉시 식물 수확", ref settings.InstantPlantHarvest);
            listing.CheckboxLabeled("즉시 파종", ref settings.InstantSowing);
            listing.CheckboxLabeled("요리 작업 즉시 완료", ref settings.InstantCooking);
            listing.CheckboxLabeled("원격 레시피 작업(실험적, 재료 운반 및 작업시간 생략)", ref settings.RemoteRecipeWork);
            if (settings.RemoteRecipeWork)
            {
                listing.Label("원격 재료 검색 반경 / Remote ingredient search radius: " +
                    settings.RemoteIngredientSearchRadius.ToString("0.##") + " cells / 칸");
                Rect radiusRow = listing.GetRect(30f);
                Rect radiusSlider = new Rect(radiusRow.x, radiusRow.y,
                    radiusRow.width * 0.68f, radiusRow.height);
                Rect radiusInput = new Rect(radiusSlider.xMax + 8f, radiusRow.y,
                    radiusRow.width - radiusSlider.width - 8f, radiusRow.height);
                float previousRadius = settings.RemoteIngredientSearchRadius;
                settings.RemoteIngredientSearchRadius = Widgets.HorizontalSlider(
                    radiusSlider, settings.RemoteIngredientSearchRadius, 1f, 1000f,
                    false, null, null, null, 1f);
                if (!Mathf.Approximately(previousRadius, settings.RemoteIngredientSearchRadius))
                    remoteIngredientSearchRadiusBuffer = settings.RemoteIngredientSearchRadius.ToString("0.##");
                Widgets.TextFieldNumeric<float>(
                    radiusInput,
                    ref settings.RemoteIngredientSearchRadius,
                    ref remoteIngredientSearchRadiusBuffer,
                    1f,
                    1000f);
                settings.RemoteIngredientSearchRadius = Mathf.Clamp(
                    settings.RemoteIngredientSearchRadius, 1f, 1000f);
            }
            listing.CheckboxLabeled("지붕 없음 구역 지정 시 즉시 지붕 제거", ref settings.InstantRoofRemoval);
            bool wasInstantFishingEnabled = settings.InstantFishing;
            listing.CheckboxLabeled("낚시 구역 즉시 낚시", ref settings.InstantFishing);
            if (!wasInstantFishingEnabled && settings.InstantFishing &&
                Current.ProgramState == ProgramState.Playing)
            {
                InstantFishingProcessor.ProcessExistingZones();
            }
            listing.CheckboxLabeled("폰의 낚시 작업 즉시 완료", ref settings.InstantFishingWork);

            listing.Gap();
            listing.Label("추가 기능");
            listing.CheckboxLabeled("조리로 인한 식중독 방지", ref settings.PreventCookingFoodPoisoning);

            listing.Gap();
            listing.Label("결과물 처리");
            listing.CheckboxLabeled("작업 결과물을 저장고로 즉시 이동", ref settings.AutoStoreWorkOutputs);
            listing.Label("작업 중 생성된 운반 가능 아이템을 허용하는 저장고로 이동합니다. 저장 공간이 없으면 생성 위치에 남습니다.");

            listing.End();
        }

        public override string SettingsCategory()
        {
            return "Cheat Work";
        }

        public static bool InstantMining => IsEnabled(s => s.InstantMining);
        public static bool InstantDeconstruction => IsEnabled(s => s.InstantDeconstruction);
        public static bool InstantRepair => IsEnabled(s => s.InstantRepair);
        public static bool InstantFloorRemoval => IsEnabled(s => s.InstantFloorRemoval);
        public static bool InstantPlantCutting => IsEnabled(s => s.InstantPlantCutting);
        public static bool InstantPlantHarvest => IsEnabled(s => s.InstantPlantHarvest);
        public static bool InstantSowing => IsEnabled(s => s.InstantSowing);
        public static bool InstantCooking => IsEnabled(s => s.InstantCooking);
        public static bool RemoteRecipeWork => IsEnabled(s => s.RemoteRecipeWork);
        public static float RemoteIngredientSearchRadius
        {
            get
            {
                return Instance == null || Instance.settings == null
                    ? 999f
                    : Instance.settings.RemoteIngredientSearchRadius;
            }
        }
        public static bool InstantRoofRemoval => IsEnabled(s => s.InstantRoofRemoval);
        public static bool InstantFishing => IsEnabled(s => s.InstantFishing);
        public static bool InstantFishingWork => IsEnabled(s => s.InstantFishingWork);
        public static bool PreventCookingFoodPoisoning => IsEnabled(s => s.PreventCookingFoodPoisoning);

        private static bool IsEnabled(System.Func<CheatWorkSettings, bool> selector)
        {
            return Instance == null || Instance.settings == null || selector(Instance.settings);
        }

        public static bool AutoStoreWorkOutputs
        {
            get
            {
                return Instance == null || Instance.settings == null ||
                    Instance.settings.AutoStoreWorkOutputs;
            }
        }
    }

    public sealed class CheatWorkSettings : ModSettings
    {
        private bool LegacyEnabled = true;
        public bool InstantMining = true;
        public bool InstantDeconstruction = true;
        public bool InstantRepair = true;
        public bool InstantFloorRemoval = true;
        public bool InstantPlantCutting = true;
        public bool InstantPlantHarvest = true;
        public bool InstantSowing = true;
        public bool InstantCooking = true;
        public bool RemoteRecipeWork = false;
        public float RemoteIngredientSearchRadius = 999f;
        public bool InstantRoofRemoval = true;
        public bool InstantFishing = true;
        public bool InstantFishingWork = false;
        public bool PreventCookingFoodPoisoning = true;
        public bool AutoStoreWorkOutputs = true;

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref LegacyEnabled, "enabled", true);
            Scribe_Values.Look(ref InstantMining, "instantMining", LegacyEnabled);
            Scribe_Values.Look(ref InstantDeconstruction, "instantDeconstruction", LegacyEnabled);
            Scribe_Values.Look(ref InstantRepair, "instantRepair", LegacyEnabled);
            Scribe_Values.Look(ref InstantFloorRemoval, "instantFloorRemoval", LegacyEnabled);
            Scribe_Values.Look(ref InstantPlantCutting, "instantPlantCutting", LegacyEnabled);
            Scribe_Values.Look(ref InstantPlantHarvest, "instantPlantHarvest", LegacyEnabled);
            Scribe_Values.Look(ref InstantSowing, "instantSowing", LegacyEnabled);
            Scribe_Values.Look(ref InstantCooking, "instantCooking", LegacyEnabled);
            Scribe_Values.Look(ref RemoteRecipeWork, "remoteRecipeWork", false);
            Scribe_Values.Look(ref RemoteIngredientSearchRadius, "remoteIngredientSearchRadius", 999f);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
                RemoteIngredientSearchRadius = Mathf.Clamp(RemoteIngredientSearchRadius, 1f, 1000f);
            Scribe_Values.Look(ref InstantRoofRemoval, "instantRoofRemoval", LegacyEnabled);
            Scribe_Values.Look(ref InstantFishing, "instantFishing", true);
            Scribe_Values.Look(ref InstantFishingWork, "instantFishingWork", false);
            Scribe_Values.Look(ref PreventCookingFoodPoisoning, "preventCookingFoodPoisoning", LegacyEnabled);
            Scribe_Values.Look(ref AutoStoreWorkOutputs, "autoStoreWorkOutputs", true);
        }
    }
}