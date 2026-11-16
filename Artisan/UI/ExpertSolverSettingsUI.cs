using Artisan.CraftingLogic.CraftData;
using Artisan.CraftingLogic.Solvers;
using Artisan.RawInformation;
using Artisan.RawInformation.Character;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Colors;
using Dalamud.Interface.Components;
using Dalamud.Interface.Textures.TextureWraps;
using Dalamud.Interface.Utility.Raii;
using ECommons;
using ECommons.DalamudServices;
using ECommons.ImGuiMethods;
using PunishLib.ImGuiMethods;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text.RegularExpressions;
using static Artisan.CraftingLogic.Solvers.ExpertSolverSettings;
using static Artisan.RawInformation.AddonExtensions;

namespace Artisan.UI;

internal class ExpertSolverSettingsUI
{
    public IDalamudTextureWrap? expertIcon;

    public enum SkillIconID
    {
        BasicSynthesis = 1501,
        CarefulSynthesis = 1986,
        RapidSynthesis = 1988,
        Groundwork = 1518,
        IntensiveSynthesis = 1514,
        PrudentSynthesis = 1520,
        MuscleMemory = 1994,

        BasicTouch = 1502,
        StandardTouch = 1516,
        AdvancedTouch = 1519,
        HastyTouch = 1989,
        PreparatoryTouch = 1507,
        PreciseTouch = 1524,
        PrudentTouch = 1535,
        TrainedFinesse = 1997,
        Reflect = 1982,
        RefinedTouch = 1522,
        DaringTouch = 1998,

        ByregotsBlessing = 1975,
        TrainedEye = 1981,
        DelicateSynthesis = 1503,

        Veneration = 1995,
        Innovation = 1987,
        GreatStrides = 1955,
        TricksOfTrade = 1990,
        MastersMend = 1952,
        Manipulation = 1985,
        WasteNot = 1992,
        WasteNot2 = 1993,
        Observe = 1954,
        CarefulObservation = 1984,
        FinalAppraisal = 1983,
        HeartAndSoul = 1996,
        QuickInnovation = 1999,
        ImmaculateMend = 1950,
        TrainedPerfection = 1926,

        MaterialMiracle = 61277,
        SteadyHand = 1953,
    }

    public Dictionary<string, Vector4> ConditionColors = new()
    {
        { "Normal",    new(1.000f, 1.000f, 1.000f, 1f) },
        { "Centered",  new(0.949f, 0.863f, 0.137f, 1f) },
        { "Sturdy",    new(0.153f, 0.718f, 0.871f, 1f) },
        { "Pliant",    new(0.043f, 0.831f, 0.043f, 1f) },
        { "Malleable", new(0.200f, 0.400f, 1.000f, 1f) },
        { "Primed",    new(0.769f, 0.220f, 0.984f, 1f) },
        { "Good",      new(1.000f, 0.353f, 0.408f, 1f) },
        { "Good Omen", new(1.000f, 0.843f, 0.722f, 1f) },
        { "Robust",    new(0.373f, 0.773f, 1.000f, 1f) },
        { "Excellent", new(0.992f, 0.820f, 1.000f, 1f) },
    };

    public ExpertSolverSettingsUI()
    {
        var tex = Svc.PluginInterface.UiBuilder.LoadUld("ui/uld/RecipeNoteBook.uld");
        expertIcon = tex?.LoadTexturePart("ui/uld/RecipeNoteBook_hr1.tex", 14);
    }

    public bool DrawGeneralSettings(ExpertSolverSettings s)
    {
        bool changed = false;

        ImGui.PushItemWidth(250);
        changed |= SliderIntWithIcons("ImmacMissingDura", ref s.ImmacMissingDura, 30, 80, "缺少以下{0}时优先使用 [s!ImmaculateMend]", [DurabilityString.ToLower()]);

        ImGui.PushItemWidth(250);
        changed |= SliderIntWithIcons("ManipClipTurns", ref s.ManipClipTurns, 0, 10, "[s!Manipulation] 剩余以下步数时重新使用");

        ImGui.Dummy(new Vector2(0, 5f));
        DrawIconText("[s!TrainedPerfection] 的使用技能");
        HelpMarkerWithIcons(["“后期”选项会尝试在 [s!Innovation] 和 [s!GreatStrides] 下使用 [s!PreparatoryTouch]。", "“根据状态选择”在中性的{0}下默认使用 [s!Groundwork]。"], [ConditionString.ToLower()]);
        ImGui.PushItemWidth(400);
        if (ImGui.BeginCombo("##midUseTPSetting", s.GetMidUseTPSettingName(s.MidUseTP)))
        {
            foreach (MidUseTPSetting x in Enum.GetValues<MidUseTPSetting>())
            {
                if (ImGui.Selectable(s.GetMidUseTPSettingName(x)))
                {
                    s.MidUseTP = x;
                    changed = true;
                }
            }
            ImGui.EndCombo();
        }
        if (s.MidUseTP != MidUseTPSetting.MidUseTPDuringQuality)
        {
            ImGui.PushItemWidth(150);
            changed |= SliderIntWithIcons("MidMaxBaitStepsForTP", ref s.MidMaxBaitStepsForTP, 0, 5, "[s!TrainedPerfection] 期间，最多 [s!Observe] 以下次数以等待更好的{0}（0 为禁用）", [ConditionString.ToLower()]);
            HelpMarkerWithIcons(["为 [s!Groundwork] 等待 [c!Malleable]。", "为 [s!PreparatoryTouch] 等待 [c!Good] 或 [c!Pliant]。"]);
        }

        ImGui.Dummy(new Vector2(0, 5f));
        ImGui.TextWrapped($"伊修加德重建");
        ImGui.Indent();
        changed |= ImGui.Checkbox("伊修加德重建配方达到最高档后继续提升品质", ref s.MaxIshgardRecipes);
        ImGuiComponents.HelpMarker("尝试最大化品质，以获取更多苍穹积分。");
        ImGui.Unindent();

        ImGui.TextWrapped($"宇宙探索");
        ImGui.Indent();
        changed |= ImGui.Checkbox("宇宙探索配方达到第三档后继续提升至最高品质", ref s.MaxCosmicRecipes);
        changed |= ImGui.Checkbox("覆盖各配方的宇宙探索设置###overrideCosmic", ref s.OverrideCosmicRecipeSettings);
        ImGuiComponents.HelpMarker("宇宙探索设置默认按配方保存。启用后，统一使用下方设置。");
        ImGui.Indent();
        if (!s.OverrideCosmicRecipeSettings) ImGui.BeginDisabled();
        ImGui.Dummy(new Vector2(0, 2f));
        DrawIconText("[s!MaterialMiracle] 使用方式");
        ImGui.Indent();
        ImGui.PushItemWidth(250);
        changed |= SliderIntWithIcons("MaxMaterialMiracleUses", ref s.MaxMaterialMiracleUses, 0, 3, "每次制作最多使用次数");
        ImGuiComponents.HelpMarker("允许多次使用时，增益结束后会立即再次使用。");
        if (s.MaxMaterialMiracleUses > 0)
        {
            ImGui.PushItemWidth(250);
            if (ImGui.BeginCombo("开始时机##mmSet", s.GetMMSet(s.UseMMWhen)))
            {
                foreach (MMSet x in Enum.GetValues<MMSet>())
                {
                    if (ImGui.Selectable(s.GetMMSet(x)))
                    {
                        s.UseMMWhen = x;
                        changed = true;
                    }
                }
                ImGui.EndCombo();
            }
            if (s.UseMMWhen == MMSet.Steps)
            {
                ImGui.PushItemWidth(250);
                changed |= SliderIntWithIcons("MinimumStepsBeforeMiracle", ref s.MinimumStepsBeforeMiracle, 0, 20, "步数");
            }
        }
        ImGui.Unindent();

        ImGui.Dummy(new Vector2(0, 5f));
        ImGui.PushItemWidth(250);
        changed |= SliderIntWithIcons("MaxSteadyUses", ref s.MaxSteadyUses, 0, 2, "每次制作最多使用 [s!SteadyHand] 的次数");
        HelpMarkerWithIcons(["尽早使用 [s!SteadyHand]，保证 [s!RapidSynthesis] 成功。", "设为 0 可禁用。"]);
        if (!s.OverrideCosmicRecipeSettings) ImGui.EndDisabled();
        ImGui.Unindent();
        ImGui.Unindent();

        return changed;
    }

    public bool DrawOpenerSettings(ExpertSolverSettings s)
    {
        bool changed = false;
        try
        {
            ImGui.TextWrapped($"起手技能");
            ImGui.PushItemWidth(400);
            if (ImGui.BeginCombo("##OpenerAction", s.GetOpenerSet(s.OpenerAction)))
            {
                foreach (OpenerSet x in Enum.GetValues<OpenerSet>())
                {
                    if (ImGui.Selectable(s.GetOpenerSet(x)))
                    {
                        s.OpenerAction = x;
                        changed = true;
                    }
                }
                ImGui.EndCombo();
            }

            if (s.OpenerAction != OpenerSet.MuMe)
            {
                ImGui.Dummy(new Vector2(0, 5f));
                changed |= CheckboxWithIcons("ReflectQuickInno", ref s.ReflectQuickInno, "在 [s!Reflect] 前使用 [s!QuickInnovation]");
            }

            if (s.OpenerAction != OpenerSet.Reflect)
            {
                ImGui.Dummy(new Vector2(0, 5f));
                DrawIconText("[s!MuscleMemory] 增益期间");
                ImGui.Indent();
                changed |= CheckboxWithIcons("MuMeIntensiveGood", ref s.MuMeIntensiveGood, "[c!Good] 时优先使用 [s!IntensiveSynthesis]（400%），[s!RapidSynthesis] 的效率为 500%");
                changed |= CheckboxWithIcons("MuMeIntensiveMalleable", ref s.MuMeIntensiveMalleable, "[c!Malleable] 时使用 [s!HeartAndSoul] → [s!IntensiveSynthesis]（可用时）");
                changed |= CheckboxWithIcons("MuMePrimedManip", ref s.MuMePrimedManip, "[c!Primed] 且已有 [s!Veneration] 时，使用 [s!Manipulation]");
                HelpMarkerWithIcons("关闭后，[s!MuscleMemory] 期间仅在 [c!Pliant] 时使用 [s!Manipulation]。");
                changed |= CheckboxWithIcons("MuMeAllowObserve", ref s.MuMeAllowObserve, "[c!Normal] 或其他无关{0}下使用 [s!Observe]，暂缓使用 [s!RapidSynthesis]", [ConditionString.ToLower()]);
                HelpMarkerWithIcons("消耗 [s!MuscleMemory] 步数以节省{0}。", [DurabilityString.ToLower()]);
                changed |= CheckboxWithIcons("MuMeIntensiveLastResort", ref s.MuMeIntensiveLastResort, "[s!MuscleMemory] 仅剩 1 步且并非 [c!Centered] 时，使用 [s!IntensiveSynthesis]（必要时先用 [s!HeartAndSoul]）");
                HelpMarkerWithIcons("最后一步为 [c!Centered] 时仍使用 [s!RapidSynthesis]。");

                ImGui.Dummy(new Vector2(0, 5f));
                DrawIconText("仅在 [s!MuscleMemory] 剩余步数超过以下数值时使用这些技能");
                ImGuiComponents.HelpMarker($"求解器仍只会在合适的{ConditionString.ToLower()}下使用这些技能。");
                // these have a minimum of 1 to avoid using a buff on the final turn of MuMe
                ImGui.PushItemWidth(250);
                SliderIntWithIcons("MuMeMinStepsForManip", ref s.MuMeMinStepsForManip, 1, 5, "[s!Manipulation]");
                ImGui.PushItemWidth(250);
                SliderIntWithIcons("MuMeMinStepsForVene", ref s.MuMeMinStepsForVene, 1, 5, "[s!Veneration]");
                ImGui.Unindent();
            }
        }
        catch (Exception ex)
        {
            ex.Log();
        }
        return changed;
    }

    public bool DrawPreQualitySettings(ExpertSolverSettings s)
    {
        bool changed = false;
        try
        {
            ImGuiEx.TextWrapped(ImGuiColors.DalamudYellow, $"这些设置适用于起手结束后、{Buffs.InnerQuiet.NameOfBuff()} 尚未叠满的阶段。");

            // Pre-quality dura/CP settings
            ImGui.Dummy(new Vector2(0, 5f));
            ImGui.TextWrapped($"通用");
            ImGui.Indent();

            changed |= CheckboxWithIcons("MidBaitPliantWithObservePreQuality", ref s.MidBaitPliantWithObservePreQuality, "{0}告急时，使用 [s!Observe] 等待适合 [s!Manipulation] 的{1}", [DurabilityString.ToLower(), ConditionString.ToLower()]);
            HelpMarkerWithIcons(["等待 [c!Pliant]，启用对应选项时也会等待 [c!Primed]。", "关闭后，无论{0}如何都会立即使用 [s!Manipulation]。"], [ConditionString.ToLower()]);

            ImGui.Dummy(new Vector2(0, 5f));
            DrawIconText("在 [c!Primed] 时使用 [s!Manipulation]");
            ImGui.PushItemWidth(400);
            if (ImGui.BeginCombo("##PQPrimedManip", s.GetPQPrimedManipSet(s.PQPrimedManip)))
            {
                foreach (PQPrimedManipSet x in Enum.GetValues<PQPrimedManipSet>())
                {
                    if (ImGui.Selectable(s.GetPQPrimedManipSet(x)))
                    {
                        s.PQPrimedManip = x;
                        changed = true;
                    }
                }
                ImGui.EndCombo();
            }

            ImGui.Dummy(new Vector2(0, 5f));
            DrawIconText("使用 [s!WasteNot]");
            ImGui.PushItemWidth(300);
            if (ImGui.BeginCombo("##PQWasteNot", s.GetPQWasteNotSet(s.PQWasteNot)))
            {
                foreach (PQWasteNotSet x in Enum.GetValues<PQWasteNotSet>())
                {
                    if (ImGui.Selectable(s.GetPQWasteNotSet(x)))
                    {
                        s.PQWasteNot = x;
                        changed = true;
                    }
                }
                ImGui.EndCombo();
            }
            if (s.PQWasteNot != PQWasteNotSet.Never)
            {
                ImGui.Indent();
                ImGui.PushItemWidth(250);
                changed |= SliderIntWithIcons("PQWasteNotMaxIQ", ref s.PQWasteNotMaxIQ, 0, 9, "仅在{0}层数不超过此值时", [Buffs.InnerQuiet.NameOfBuff()]);
                ImGui.Unindent();
            }

            ImGui.Unindent();

            // Pre-quality progress settings
            ImGui.Dummy(new Vector2(0, 5f));
            ImGui.TextWrapped($"{ProgressString}");
            ImGui.Indent();
            DrawIconText("确保{0}完成的时机", [ProgressString.ToLower()]);
            HelpMarkerWithIcons(["通常，求解器会根据每个{0}，选择提升{1}或{2}。", "但在{3}叠满且处于 [s!Innovation] 时，提升{1}的机会较少。", "可用此设置指定{1}的完成时机。"], [ConditionString.ToLower(), ProgressString.ToLower(), QualityString.ToLower(), Buffs.InnerQuiet.NameOfBuff()]);
            ImGui.PushItemWidth(400);
            if (ImGui.BeginCombo("##whenToForceProgressSetting", s.GetWhenToForceProgressSettingName(s.WhenToForceProgress)))
            {
                foreach (WhenToForceProgressSetting x in Enum.GetValues<WhenToForceProgressSetting>())
                {
                    if (ImGui.Selectable(s.GetWhenToForceProgressSettingName(x)))
                    {
                        s.WhenToForceProgress = x;
                        changed = true;
                    }
                }
                ImGui.EndCombo();
            }
            if (s.WhenToForceProgress != WhenToForceProgressSetting.WhenToForceProgressNever)
            {
                ImGui.Dummy(new Vector2(0, 3f));
                ImGui.Indent();
                changed |= CheckboxWithIcons("ForceProgressVene", ref s.ForceProgressVene, "强制提升{0}且进展缺口较大时，使用 [s!Veneration]", [ProgressString.ToLower()]);
                DrawIconText("强制提升{1}时，最多 [s!Observe] 以下次数，以等待适合 [s!RapidSynthesis] 的{0}", [ConditionString.ToLower(), ProgressString.ToLower()]);
                HelpMarkerWithIcons("等待 [c!Centered]、[c!Sturdy]/[c!Robust] 或 [c!Malleable]。");
                ImGui.PushItemWidth(250);
                changed |= ImGui.SliderInt("（-1 为不限次数，0 为禁用）##ForceProgressMaxBait", ref s.ForceProgressMaxBait, -1, 10);
                ImGui.Unindent();
            }

            ImGui.Dummy(new Vector2(0, 5f));
            DrawIconText("{0}较低且需要使用 [s!RapidSynthesis] 时", [DurabilityString.ToLower()]);
            ImGui.PushItemWidth(400);
            if (ImGui.BeginCombo("##midKeepHighDuraSetting", s.GetMidKeepHighDuraSettingName(s.MidKeepHighDura)))
            {
                foreach (MidKeepHighDuraSetting x in Enum.GetValues<MidKeepHighDuraSetting>())
                {
                    if (ImGui.Selectable(s.GetMidKeepHighDuraSettingName(x)))
                    {
                        s.MidKeepHighDura = x;
                        changed = true;
                    }
                }
                ImGui.EndCombo();
            }

            ImGui.Dummy(new Vector2(0, 5f));
            DrawIconText("[c!Good] 且仍需提升{0}时", [ProgressString.ToLower()]);
            HelpMarkerWithIcons("关闭后，即使{0}尚未完成，也会在 [c!Good] 下使用 [s!PreciseTouch] 或 [s!TricksOfTrade]，具体取决于其他设置。", [ProgressString.ToLower()]);
            if (ImGui.BeginCombo("##midAllowIntensiveSetting", s.GetMidAllowIntensiveSettingName(s.MidAllowIntensive)))
            {
                foreach (MidAllowIntensiveSetting x in Enum.GetValues<MidAllowIntensiveSetting>())
                {
                    if (ImGui.Selectable(s.GetMidAllowIntensiveSettingName(x)))
                    {
                        s.MidAllowIntensive = x;
                        changed = true;
                    }
                }
                ImGui.EndCombo();
            }

            ImGui.Dummy(new Vector2(0, 5f));
            changed |= CheckboxWithIcons("MidAllowVenerationGoodOmen", ref s.MidAllowVenerationGoodOmen, "[c!GoodOmen] 且{0}缺口较大时，使用 [s!Veneration]", [ProgressString.ToLower()]);
            HelpMarkerWithIcons("仅在下一步 [c!Good] 下的 [s!IntensiveSynthesis] 需要 [s!Veneration] 才能完成{0}时使用。", [ProgressString.ToLower()]);
            ImGui.Unindent();

            // Pre-quality Inner Quiet settings
            ImGui.Dummy(new Vector2(0, 5f));
            ImGui.TextWrapped($"{Buffs.InnerQuiet.NameOfBuff()}");
            ImGui.Indent();
            DrawIconText("[c!Good] 时使用 [s!PreciseTouch]");
            ImGui.PushItemWidth(300);
            if (ImGui.BeginCombo("##PQGoodPrecise", s.GetPQGoodPreciseSet(s.PQGoodPrecise)))
            {
                foreach (PQGoodPreciseSet x in Enum.GetValues<PQGoodPreciseSet>())
                {
                    if (ImGui.Selectable(s.GetPQGoodPreciseSet(x)))
                    {
                        s.PQGoodPrecise = x;
                        changed = true;
                    }
                }
                ImGui.EndCombo();
            }

            ImGui.Dummy(new Vector2(0, 5f));
            DrawIconText("使用 [s!HeartAndSoul] 强制施放 [s!PreciseTouch]");
            ImGui.Indent();
            changed |= CheckboxWithIcons("MidAllowSturdyPreсise", ref s.MidAllowSturdyPreсise, "在 [c!Sturdy]/[c!Robust] 时");
            ImGui.PushItemWidth(250);
            changed |= SliderIntWithIcons("MidMinIQForHSPrecise", ref s.MidMinIQForHSPrecise, 0, 10, "达到以下{0}层数时（10 为禁用）", [Buffs.InnerQuiet.NameOfBuff()]);
            ImGui.Unindent();

            ImGui.Dummy(new Vector2(0, 5f));
            changed |= CheckboxWithIcons("PQAdvancedCombo", ref s.PQAdvancedCombo, "优先使用 [s!Observe] → [s!AdvancedTouch]，可替换 [s!PrudentTouch]");

            ImGui.Dummy(new Vector2(0, 5f));
            DrawIconText("使用 [s!HastyTouch] 和 [s!DaringTouch]");
            ImGui.Indent();
            changed |= CheckboxWithIcons("MidAllowCenteredHasty", ref s.MidAllowCenteredHasty, "在 [c!Centered] 时（85% 成功率，消耗 10 {0}）", [DurabilityString.ToLower()]);
            changed |= CheckboxWithIcons("MidAllowSturdyHasty", ref s.MidAllowSturdyHasty, "在 [c!Sturdy]/[c!Robust] 时（60% 成功率，消耗 5 {0}）", [DurabilityString.ToLower()]);
            ImGui.Unindent();

            ImGui.Unindent();

            // Pre-quality quality settings
            ImGui.Dummy(new Vector2(0, 5f));
            ImGui.TextWrapped($"{QualityString}");
            ImGui.Indent();

            DrawIconText("{0}层数达到以下数值时使用 [s!Innovation]（10 为禁用）", [Buffs.InnerQuiet.NameOfBuff()]);
            ImGui.Indent();
            ImGui.PushItemWidth(250);
            changed |= SliderIntWithIcons("PQPrimedInnoIQ", ref s.PQPrimedInnoIQ, 0, 10, "在 [c!Primed] 时");
            ImGui.PushItemWidth(250);
            changed |= SliderIntWithIcons("PQOtherInnoIQ", ref s.PQOtherInnoIQ, 0, 10, "在其他{0}下", [ConditionString.ToLower()]);
            ImGui.Unindent();

            ImGui.Unindent();
        }
        catch (Exception ex)
        {
            ex.Log();
        }
        return changed;
    }

    public bool DrawQualitySettings(ExpertSolverSettings s)
    {
        bool changed = false;
        try
        {
            ImGuiEx.TextWrapped(ImGuiColors.DalamudYellow, $"这些设置适用于{Buffs.InnerQuiet.NameOfBuff()}叠满后的阶段。");

            // Mid-quality dura/CP settings
            ImGui.Dummy(new Vector2(0, 5f));
            ImGui.TextWrapped($"通用");
            ImGui.Indent();
            changed |= CheckboxWithIcons("MidBaitPliantWithObserveAfterIQ", ref s.MidBaitPliantWithObserveAfterIQ, "{0}极低时，使用 [s!Observe] 等待适合恢复{0}的{1}", [DurabilityString.ToLower(), ConditionString.ToLower()]);
            HelpMarkerWithIcons(["等待 [c!Pliant]，也可能等待 [c!Primed]。", "关闭后，无论{1}如何都会立即使用恢复{0}或不消耗{0}的技能。"], [DurabilityString.ToLower(), ConditionString.ToLower()]);
            changed |= CheckboxWithIcons("MidPrimedManipAfterIQ", ref s.MidPrimedManipAfterIQ, "[c!Primed] 且剩余制作力足以利用恢复的{0}时，使用 [s!Manipulation]", [DurabilityString.ToLower()]);
            changed |= CheckboxWithIcons("MidObserveGoodOmenForTricks", ref s.MidObserveGoodOmenForTricks, "[c!GoodOmen] 且没有增益时，优先使用 [s!Observe] → [s!TricksOfTrade]");
            HelpMarkerWithIcons(["关闭后，求解器会优先使用增益技能，再将 [c!Good] 用于{0}或{1}。", "启用此选项通常更有效率。"], [ProgressString.ToLower(), QualityString.ToLower()]);
            ImGui.Unindent();

            // Mid-quality progress settings
            ImGui.Dummy(new Vector2(0, 5f));
            ImGui.TextWrapped($"{ProgressString}");
            ImGui.Indent();
            changed |= CheckboxWithIcons("MidAllowVenerationAfterIQ", ref s.MidAllowVenerationAfterIQ, "{0}缺口较大时使用 [s!Veneration]", [ProgressString.ToLower()]);
            HelpMarkerWithIcons(["即使接近制作结束，只要单次 [s!IntensiveSynthesis] 需要 [s!Veneration] 才能完成制作，就会使用。", "启用“优先提升{0}”时，以该设置为准。"], [ProgressString.ToLower()]);
            ImGui.Unindent();

            // Mid-quality action settings
            ImGui.Dummy(new Vector2(0, 5f));
            ImGui.TextWrapped($"{QualityString}");
            ImGui.Indent();

            DrawIconText("使用 [s!PreparatoryTouch]");
            ImGui.Indent();
            changed |= CheckboxWithIcons("MidAllowGoodPrep", ref s.MidAllowGoodPrep, "在 [c!Good] + [s!Innovation] + [s!GreatStrides] 下");
            HelpMarkerWithIcons("虽然单次提升的品质较高，但效率低于 [s!PreciseTouch]。");
            changed |= CheckboxWithIcons("MidAllowSturdyPrep", ref s.MidAllowSturdyPrep, "在 [c!Sturdy]/[c!Robust] + [s!Innovation] 下");
            ImGui.Unindent();

            ImGui.Dummy(new Vector2(0, 5f));
            changed |= CheckboxWithIcons("MidGSBeforeInno", ref s.MidGSBeforeInno, "在非收尾的{0}连击前使用 [s!GreatStrides]", [QualityString.ToLower()]);
            HelpMarkerWithIcons(["例如 [s!Innovation] → [s!Observe] → [s!AdvancedTouch]。", "消耗更多制作力以节省{0}，可能避免使用一次高成本的{0}恢复技能。"], [DurabilityString.ToLower()]);

            ImGui.Dummy(new Vector2(0, 5f));
            DrawIconText("[c!Good] 且仅有 [s!GreatStrides] 时");
            HelpMarkerWithIcons(["“免费”的 [s!PreparatoryTouch] 指在 [s!TrainedPerfection] 下使用，可在{0}前阶段设置中启用。", "将 [s!QuickInnovation] 留给收尾阶段紧急使用的 [s!ByregotsBlessing] 效率最高，但并非总是需要。"], [QualityString]);
            ImGui.PushItemWidth(350);
            if (ImGui.BeginCombo("##midAllowQuickInnoGoodSetting", s.GetQQuickInnoGoodSet(s.QQuickInnoGood)))
            {
                foreach (QQuickInnoGoodSet x in Enum.GetValues<QQuickInnoGoodSet>())
                {
                    if (ImGui.Selectable(s.GetQQuickInnoGoodSet(x)))
                    {
                        s.QQuickInnoGood = x;
                        changed = true;
                    }
                }
                ImGui.EndCombo();
            }
            ImGui.Unindent();
        }
        catch (Exception ex)
        {
            ex.Log();
        }
        return changed;
    }

    public bool DrawFinisherSettings(ExpertSolverSettings s)
    {
        bool changed = false;
        try
        {
            ImGuiEx.TextWrapped(ImGuiColors.DalamudYellow, $"这些设置适用于接近最高{QualityString.ToLower()}或其他手段即将耗尽时。");

            ImGui.Dummy(new Vector2(0, 5f));
            DrawIconText("使用 [s!CarefulObservation] 尝试触发 [c!Good]");
            ImGui.Indent();
            changed |= CheckboxWithIcons("FinisherBaitGoodByregot", ref s.FinisherBaitGoodByregot, "为 [s!ByregotsBlessing] 提供增益，弥补 [s!GreatStrides] 的缺口");
            HelpMarkerWithIcons("[s!GreatStrides] + [s!ByregotsBlessing] 足以达标，但制作力不足以使用 [s!GreatStrides] 或普通 [s!Observe] 时触发。");
            changed |= CheckboxWithIcons("EmergencyCPBaitGood", ref s.EmergencyCPBaitGood, "制作力极低时为 [s!TricksOfTrade] 等待状态");
            HelpMarkerWithIcons("其他手段全部耗尽，且 [s!ByregotsBlessing] 仍不足以满足{0}需求时触发。", [QualityString.ToLower()]);
            ImGui.Unindent();

            ImGui.Dummy(new Vector2(0, 5f));
            changed |= CheckboxWithIcons("FinisherUseQuickInno", ref s.FinisherUseQuickInno, "制作力不足时使用 [s!QuickInnovation] 收尾");
            HelpMarkerWithIcons("制作力不足以使用 [s!Innovation] 或 [s!GreatStrides]，但 [s!QuickInnovation] 足以达到{0}目标时使用。", [QualityString.ToLower()]);
            changed |= CheckboxWithIcons("RapidSynthYoloAllowed", ref s.RapidSynthYoloAllowed, "无其他手段时允许使用 [s!RapidSynthesis] 完成制作");
            ImGuiComponents.HelpMarker($"关闭后，求解器将停止操作，可能中断挂机专家配方制作。通常可以启用，仅在制作力或{DurabilityString.ToLower()}耗尽时触发。");
        }
        catch (Exception ex)
        {
            ex.Log();
        }
        return changed;
    }

    public bool DrawAllSettings(ExpertSolverSettings s, bool startOpen)
    {
        bool changed = false;

        ImGuiTreeNodeFlags flags = startOpen ? ImGuiTreeNodeFlags.DefaultOpen : ImGuiTreeNodeFlags.None;
        if (ImGui.CollapsingHeader("通用", flags))
        {
            ImGui.Dummy(new Vector2(0, 5f));
            changed |= DrawGeneralSettings(s);
            ImGui.Dummy(new Vector2(0, 5f));
        }
        if (ImGui.CollapsingHeader("起手", flags))
        {
            ImGui.Dummy(new Vector2(0, 5f));
            changed |= DrawOpenerSettings(s);
            ImGui.Dummy(new Vector2(0, 5f));
        }

        if (ImGui.CollapsingHeader($"主要循环——{QualityString}前阶段", flags))
        {
            ImGui.Dummy(new Vector2(0, 5f));
            changed |= DrawPreQualitySettings(s);
            ImGui.Dummy(new Vector2(0, 5f));
        }

        if (ImGui.CollapsingHeader($"主要循环——{QualityString}阶段", flags))
        {
            ImGui.Dummy(new Vector2(0, 5f));
            changed |= DrawQualitySettings(s);
            ImGui.Dummy(new Vector2(0, 5f));
        }

        if (ImGui.CollapsingHeader($"收尾", flags))
        {
            ImGui.Dummy(new Vector2(0, 5f));
            changed |= DrawFinisherSettings(s);
        }

#if DEBUG
        ImGui.Dummy(new Vector2(0, 5f));
        changed |= ImGui.Checkbox("调试：仅观察###debugObserve", ref s.DebugObserveOnly);
        HelpMarkerWithIcons("注意：仅反复使用 [s!Observe] 和 [s!TricksOfTrade]，用于采集状态数据。");
        changed |= ImGui.Checkbox("调试：仅改革###debugInnovate", ref s.DebugInnovateOnly);
        HelpMarkerWithIcons("注意：仅反复使用 [s!Innovation]，用于采集状态数据，速度比 [s!Observe] 更快。");
#endif

        return changed;
    }

    public bool DrawGlobalSettings(ExpertSolverSettings s)
    {
        bool changed = false;
        try
        {
            ImGui.TextWrapped($"专家配方求解器专用于专家配方。");
            if (expertIcon != null)
            {
                ImGui.TextWrapped($"此求解器仅适用于制作笔记中带有");
                ImGui.SameLine();
                ImGui.Image(expertIcon.Handle, expertIcon.Size, new Vector2(0, 0), new Vector2(1, 1), new Vector4(0.94f, 0.57f, 0f, 1f));
                ImGui.SameLine();
                ImGui.TextWrapped($"图标的配方。");
            }

            ImGui.Dummy(new Vector2(0, 5f));
            ImGuiEx.TextWrapped(ImGuiColors.DalamudYellow, $"重要提示：默认设置已针对性能进行调整。修改可能显著降低求解效果，请谨慎调整。");
            if (ImGui.Checkbox("我已了解，进入设置", ref P.Config.AcknowledgeExpertSettings))
            {
                P.Config.Save();
            }

            ImGui.Dummy(new Vector2(0, 5f));

            if (P.Config.AcknowledgeExpertSettings)
            {
                ImGui.Indent();
                changed |= DrawAllSettings(s, false);
                ImGui.Unindent();

                ImGui.Indent();
                ImGui.TextWrapped($"专家配方方案");
                ImGui.Indent();
                changed |= ImGui.Checkbox("启用专家求解器方案", ref s.EnableExpertProfiles);
                ImGuiComponents.HelpMarker("方案可为不同配方保存不同的专家求解器设置，适合高级用户。默认设置已适用于大多数专家配方。");

                if (s.EnableExpertProfiles)
                {
                    if (IconButtons.IconTextButton(FontAwesomeIcon.ExternalLinkAlt, "创建或编辑专家求解器方案"))
                    {
                        P.PluginUi.OpenWindow = OpenWindow.ExpertProfiles;
                    }
                }
                ImGui.Unindent();

                ImGui.Dummy(new Vector2(0, 5f));
                if (ImGuiEx.ButtonCtrl("恢复专家求解器默认设置"))
                {
                    P.Config.ExpertSolverConfig = new();
                    changed |= true;
                }

                ImGui.Dummy(new Vector2(0, 10f));
                ImGui.Unindent();
            }

            return changed;
        }
        catch { }
        return changed;
    }

    /// <summary>
    /// Custom HelpMarker that supports skill icons and colorful condition dots.
    /// </summary>
    /// <param name="str">The helpText string with custom markup.</param>
    /// <param name="args">Substitution strings for the helpText string.</param>
    public void HelpMarkerWithIcons(string str, object[]? args = null) => HelpMarkerWithIcons([str], args);

    /// <summary>
    /// Custom HelpMarker that supports skill icons and colorful condition dots.
    /// </summary>
    /// <param name="lines">An Array of helpText strings with custom markup.</param>
    /// <param name="args">Substitution strings for each helpText string.</param>
    public void HelpMarkerWithIcons(string[] lines, object[]? args = null)
    {
        if (args == null)
            args = [];

        ImGui.SameLine();

        using (ImRaii.PushFont(UiBuilder.IconFont))
            ImGui.TextDisabled(FontAwesomeIcon.InfoCircle.ToIconString());

        if (ImGui.IsItemHovered())
        {
            using (ImRaii.Tooltip())
            {
                foreach (string str in lines)
                    DrawIconText(str, args);
            }
        }
    }

    /// <summary>
    /// Custom ImGui.Checkbox that supports skill icons and colorful condition dots in its label.
    /// </summary>
    /// <param name="ID">A unique ID for the checkbox.</param>
    /// <param name="val">The boolean setting to attach to the checkbox.</param>
    /// <param name="str">The string with custom markup for the checkbox's label.</param>
    /// <param name="args">Substitution strings for the checkbox's label.</param>
    public bool CheckboxWithIcons(string ID, ref bool val, string str, object[]? args = null)
    {
        if (args == null)
            args = [];

        bool changed = false;

        ImGui.PushID(ID);
        changed |= ImGui.Checkbox($"##{ID}", ref val);
        ImGui.SameLine(0.0f, 4.0f);

        DrawIconText(str, args);

        ImGui.PopID();
        return changed;
    }

    /// <summary>
    /// Custom ImGui.SliderInt that supports skill icons and colorful condition dots in its label.
    /// </summary>
    /// <param name="ID">A unique ID for the slider.</param>
    /// <param name="val">The int setting to attach to the slider.</param>
    /// <param name="min">Minimum value for the slider.</param>
    /// <param name="max">Maximum value for the slider.</param>
    /// <param name="str">The string with custom markup for the slider's label.</param>
    /// <param name="args">Substitution strings for the slider's label.</param>
    public bool SliderIntWithIcons(string ID, ref int val, int min, int max, string str, object[]? args = null)
    {
        if (args == null)
            args = [];

        bool changed = false;

        ImGui.PushID(ID);
        changed |= ImGui.SliderInt($"##{ID}", ref val, min, max);
        ImGui.SameLine(0.0f, 4.0f);

        DrawIconText(str, args);

        ImGui.PopID();
        return changed;
    }

    /// <summary>
    /// Draws Text, colorized Text, and Image elements from a string with custom markup.
    /// </summary>
    /// <param name="str">The string with custom markup to be rendered.</param>
    /// <param name="args">Substitution strings for the primary string.</param>
    /// <param name="color">The color to be used for standard strings.</param>
    public void DrawIconText(string str, object[]? args = null, Vector4? color = null)
    {
        if (args == null)
            args = [];
        if (color == null)
            color = ImGuiColors.DalamudWhite;

        SkillIconID skillIcon;
        Condition condition;
        Skills skill;
        string formatStr = String.Format(str, args);
        string[] parts = Regex.Split(formatStr, @"(\[.+?\])");
        for (int i = 0; i < parts.Length; i++)
        {
            float spacing = 2.0f;
            string part = parts[i];
            if (part.StartsWith("[c!"))
            {
                // Render a condition dot (●) with the appropriate color and the localized condition name
                Vector4 condColor;
                string c = part[3..^1];
                if (ConditionColors.TryGetValue(c, out condColor))
                {
                    ImGuiEx.Text(condColor, "● ");
                    ImGui.SameLine(0.0f, 0.0f);
                }
                if (Enum.TryParse(c, out condition))
                    ImGuiEx.Text(color, condition.ToLocalizedString());
                spacing = 0.0f;
            }
            else if (part.StartsWith("[s!"))
            {
                // Render a skill icon and the localized skill name
                string s = part[3..^1];
                if (Enum.TryParse(s, out skillIcon))
                {
                    uint iconID = (uint)skillIcon;
                    ImGui.Image(P.Icons.TryLoadIconAsync(iconID).Result.Handle, new Vector2(20f, 20f));
                    ImGui.SameLine(0.0f, 4.0f);
                }
                if (Enum.TryParse(s, out skill))
                {
                    ImGuiEx.Text(color, skill.NameOfAction());
                    spacing = 0.0f;
                }
            }
            else if (part == "[ex]")
            {
                // Render the expert crafting icon
                ImGui.SetCursorPosY(ImGui.GetCursorPosY() + 4.0f);
                ImGui.Image(expertIcon.Handle, new Vector2(36f, 18f), new Vector2(0, 0), new Vector2(1, 1), new Vector4(0.94f, 0.57f, 0f, 1f));
                spacing = 4.0f;
            }
            else
            {
                // Plain text
                ImGuiEx.Text(color, part);
            }

            if (i < parts.Length - 1)
                ImGui.SameLine(0.0f, spacing);
        }
    }
}
