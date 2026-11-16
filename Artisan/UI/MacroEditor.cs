using Artisan.CraftingLogic;
using Condition = Artisan.CraftingLogic.CraftData.Condition;
using Artisan.CraftingLogic.Solvers;
using Artisan.GameInterop;
using Artisan.RawInformation;
using Artisan.RawInformation.Character;
using Dalamud.Interface;
using Dalamud.Interface.Components;
using Dalamud.Interface.Windowing;
using ECommons.ImGuiMethods;
using ECommons.Logging;
using Dalamud.Bindings.ImGui;
using Newtonsoft.Json;
using System;
using System.Linq;
using System.Numerics;

namespace Artisan.UI
{
    internal class MacroEditor : Window
    {
        private MacroSolverSettings.Macro SelectedMacro;
        private bool renameMode = false;
        private string renameMacro = "";
        private int selectedStepIndex = -1;
        private bool Raweditor = false;
        private static string _rawMacro = string.Empty;
        private bool raphael_cache = false;

        public MacroEditor(MacroSolverSettings.Macro macro, bool raphael_cache = false) : base($"宏编辑器###{macro.ID}", ImGuiWindowFlags.None)
        {
            this.raphael_cache = raphael_cache;
            SelectedMacro = macro;
            selectedStepIndex = macro.Steps.Count - 1;
            this.IsOpen = true;
            P.ws.AddWindow(this);
            this.Size = new Vector2(600, 600);
            this.SizeCondition = ImGuiCond.Appearing;
            ShowCloseButton = true;

            Crafting.CraftStarted += OnCraftStarted;
        }

        public override void PreDraw()
        {
            if (!P.Config.DisableTheme)
            {
                P.Style.Push();
                P.StylePushed = true;
            }

        }

        public override void PostDraw()
        {
            if (P.StylePushed)
            {
                P.Style.Pop();
                P.StylePushed = false;
            }
        }

        public override void OnClose()
        {
            Crafting.CraftStarted -= OnCraftStarted;
            base.OnClose();
            P.ws.RemoveWindow(this);
        }

        public override void Draw()
        {
            try
            {
                if (SelectedMacro.ID != 0)
                {
                    if (!renameMode)
                    {
                        ImGui.TextUnformatted($"当前宏 {SelectedMacro.Name}");
                        ImGui.SameLine();
                        if (ImGuiComponents.IconButton(FontAwesomeIcon.Pen))
                        {
                            renameMode = true;
                        }
                    }
                    else
                    {
                        renameMacro = SelectedMacro.Name!;
                        if (ImGui.InputText("", ref renameMacro, 64, ImGuiInputTextFlags.EnterReturnsTrue))
                        {
                            SelectedMacro.Name = renameMacro;
                            P.Config.Save();

                            renameMode = false;
                            renameMacro = String.Empty;
                        }
                    }
                    if (ImGui.Button("删除宏（按住 Ctrl）") && ImGui.GetIO().KeyCtrl)
                    {
                        if (raphael_cache)
                        {
                            var copy = RaphaelCache.CurrentCache.Where(kv => kv.Value == SelectedMacro);
                            //really should be just one but is it for sure??
                            foreach (var kv in copy)
                            {
                                RaphaelCache.CurrentCache.TryRemove(kv);
                            }
                        }
                        else
                        {
                            P.Config.MacroSolverConfig.Macros.Remove(SelectedMacro);
                            foreach (var e in P.Config.RecipeConfigs)
                                if (e.Value.SolverType == typeof(MacroSolverDefinition).FullName && e.Value.SolverFlavour == SelectedMacro.ID)
                                    P.Config.RecipeConfigs.Remove(e.Key); // TODO: do we want to preserve other configs?..
                        }
                        P.Config.Save();
                        SelectedMacro = new();
                        selectedStepIndex = -1;

                        this.IsOpen = false;
                    }
                    ImGui.SameLine();
                    if (ImGui.Button("文本编辑器"))
                    {
                        _rawMacro = string.Join("\r\n", SelectedMacro.Steps.Select(x => $"{x.Action.NameOfAction()}"));
                        Raweditor = !Raweditor;
                    }

                    ImGui.SameLine();
                    var exportButton = ImGuiHelpers.GetButtonSize("导出宏");
                    ImGui.SetCursorPosX(ImGui.GetContentRegionMax().X - exportButton.X);

                    if (ImGui.Button("导出宏###ExportButton"))
                    {
                        ImGui.SetClipboardText(JsonConvert.SerializeObject(SelectedMacro));
                        Notify.Success("宏已复制到剪贴板。");
                    }

                    ImGui.Spacing();
                    if (ImGui.Checkbox("品质达到 100% 时跳过品质技能", ref SelectedMacro.Options.SkipQualityIfMet))
                    {
                        P.Config.Save();
                    }
                    ImGuiComponents.HelpMarker("品质达到 100% 后，跳过所有与提升品质有关的技能，包括增益技能。");
                    ImGui.SameLine();
                    if (ImGui.Checkbox($"状态并非{Condition.Poor.ToLocalizedString()}时跳过{Skills.Observe.NameOfAction()}", ref SelectedMacro.Options.SkipObservesIfNotPoor))
                    {
                        P.Config.Save();
                    }


                    if (ImGui.Checkbox("升级品质技能", ref SelectedMacro.Options.UpgradeQualityActions))
                        P.Config.Save();
                    ImGuiComponents.HelpMarker($"处于{Condition.Good.ToLocalizedString()}或{Condition.Excellent.ToLocalizedString()}状态时，将提升品质的技能升级为{Skills.PreciseTouch.NameOfAction()}，{Skills.ByregotsBlessing.NameOfAction()}除外。");
                    ImGui.SameLine();

                    if (ImGui.Checkbox("升级进展技能", ref SelectedMacro.Options.UpgradeProgressActions))
                        P.Config.Save();
                    ImGuiComponents.HelpMarker($"处于{Condition.Good.ToLocalizedString()}或{Condition.Excellent.ToLocalizedString()}状态时，将提升进展的技能升级为{Skills.IntensiveSynthesis.NameOfAction()}。");

                    ImGui.PushItemWidth(150f);
                    if (ImGui.InputInt("最低作业精度", ref SelectedMacro.Options.MinCraftsmanship))
                        P.Config.Save();
                    ImGuiComponents.HelpMarker("使用此宏时，作业精度低于该值将无法开始制作。");

                    ImGui.PushItemWidth(150f);
                    if (ImGui.InputInt("最低加工精度", ref SelectedMacro.Options.MinControl))
                        P.Config.Save();
                    ImGuiComponents.HelpMarker("使用此宏时，加工精度低于该值将无法开始制作。");

                    ImGui.PushItemWidth(150f);
                    if (ImGui.InputInt("最低制作力", ref SelectedMacro.Options.MinCP))
                        P.Config.Save();
                    ImGuiComponents.HelpMarker("使用此宏时，制作力低于该值将无法开始制作。");

                    if (!Raweditor)
                    {
                        if (ImGui.Button($"插入新技能（{Skills.BasicSynthesis.NameOfAction()}）"))
                        {
                            SelectedMacro.Steps.Insert(selectedStepIndex + 1, new() { Action = Skills.BasicSynthesis });
                            ++selectedStepIndex;
                            P.Config.Save();
                        }

                        if (selectedStepIndex >= 0)
                        {
                            if (ImGui.Button($"插入与上一步相同的技能（{SelectedMacro.Steps[selectedStepIndex].Action.NameOfAction()}）"))
                            {
                                SelectedMacro.Steps.Insert(selectedStepIndex + 1, new() { Action = SelectedMacro.Steps[selectedStepIndex].Action });
                                ++selectedStepIndex;
                                P.Config.Save();
                            }
                        }


                        ImGui.Columns(2, "actionColumns", true);
                        ImGui.SetColumnWidth(0, 220f.Scale());
                        ImGuiEx.LineCentered("###MacroActions", () => ImGuiEx.TextUnderlined("宏技能"));
                        ImGui.Indent();
                        for (int i = 0; i < SelectedMacro.Steps.Count; i++)
                        {
                            var step = SelectedMacro.Steps[i];
                            var selectedAction = ImGui.Selectable($"{i + 1}. {(step.Action == Skills.None ? "Artisan 推荐技能" : step.Action.NameOfAction())}{(step.HasExcludeCondition ? " | " : "")}{(step.HasExcludeCondition && step.ReplaceOnExclude ? step.ReplacementAction.NameOfAction() : step.HasExcludeCondition ? "跳过" : "")}###selectedAction{i}", i == selectedStepIndex);
                            if (selectedAction)
                                selectedStepIndex = i;
                        }
                        ImGui.Unindent();
                        if (selectedStepIndex >= 0)
                        {
                            var step = SelectedMacro.Steps[selectedStepIndex];

                            ImGui.NextColumn();
                            ImGuiEx.CenterColumnText($"当前技能 {(step.Action == Skills.None ? "Artisan 推荐技能" : step.Action.NameOfAction())}", true);
                            if (selectedStepIndex > 0)
                            {
                                ImGui.SameLine();
                                if (ImGuiComponents.IconButton(FontAwesomeIcon.ArrowLeft))
                                {
                                    selectedStepIndex--;
                                }
                            }

                            if (selectedStepIndex < SelectedMacro.Steps.Count - 1)
                            {
                                ImGui.SameLine();
                                if (ImGuiComponents.IconButton(FontAwesomeIcon.ArrowRight))
                                {
                                    selectedStepIndex++;
                                }
                            }

                            ImGui.Dummy(new Vector2(0, 0));
                            ImGui.SameLine();
                            if (ImGui.Checkbox($"此技能禁用升级", ref step.ExcludeFromUpgrade))
                                P.Config.Save();

                            ImGui.Spacing();
                            ImGuiEx.CenterColumnText($"在以下状态下跳过", true);

                            ImGui.BeginChild("ConditionalExcludes", new Vector2(ImGui.GetContentRegionAvail().X, step.HasExcludeCondition ? 200f : 100f), false, ImGuiWindowFlags.AlwaysAutoResize);
                            ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, new Vector2(0, 0));
                            ImGui.Columns(3, border: false);
                            if (ImGui.Checkbox(Condition.Normal.ToLocalizedString(), ref step.ExcludeNormal))
                                P.Config.Save();
                            if (ImGui.Checkbox(Condition.Poor.ToLocalizedString(), ref step.ExcludePoor))
                                P.Config.Save();
                            if (ImGui.Checkbox(Condition.Good.ToLocalizedString(), ref step.ExcludeGood))
                                P.Config.Save();
                            if (ImGui.Checkbox(Condition.Excellent.ToLocalizedString(), ref step.ExcludeExcellent))
                                P.Config.Save();

                            ImGui.NextColumn();

                            if (ImGui.Checkbox(Condition.Centered.ToLocalizedString(), ref step.ExcludeCentered))
                                P.Config.Save();
                            if (ImGui.Checkbox(Condition.Sturdy.ToLocalizedString(), ref step.ExcludeSturdy))
                                P.Config.Save();
                            if (ImGui.Checkbox(Condition.Pliant.ToLocalizedString(), ref step.ExcludePliant))
                                P.Config.Save();
                            if (ImGui.Checkbox(Condition.Malleable.ToLocalizedString(), ref step.ExcludeMalleable))
                                P.Config.Save();

                            ImGui.NextColumn();

                            if (ImGui.Checkbox(Condition.Primed.ToLocalizedString(), ref step.ExcludePrimed))
                                P.Config.Save();
                            if (ImGui.Checkbox(Condition.GoodOmen.ToLocalizedString(), ref step.ExcludeGoodOmen))
                                P.Config.Save();
                            if (ImGui.Checkbox(Condition.Robust.ToLocalizedString(), ref step.ExcludeRobust))
                                P.Config.Save();

                            ImGui.Columns(1);
                            ImGui.PopStyleVar();

                            if (step.HasExcludeCondition)
                            {
                                ImGuiEx.CenterColumnText($"状态排除选项", true);
                                if (ImGui.Checkbox($"以指定技能替换被跳过的技能", ref step.ReplaceOnExclude))
                                    P.Config.Save();

                                if (step.ReplaceOnExclude)
                                {
                                    if (ImGui.BeginCombo("###Select Replacement", step.ReplacementAction.NameOfAction()))
                                    {
                                        if (ImGui.Selectable($"Artisan 推荐技能"))
                                        {
                                            step.ReplacementAction = Skills.None;
                                            P.Config.Save();
                                        }

                                        ImGuiComponents.HelpMarker("使用适用的默认求解器提供推荐，普通配方使用普通求解器，专家配方使用专家求解器。");

                                        if (ImGui.Selectable($"加工连击"))
                                        {
                                            step.ReplacementAction = Skills.TouchCombo;
                                            P.Config.Save();
                                        }

                                        ImGuiComponents.HelpMarker("根据实际使用的上一个技能，执行三段加工连击中的相应步骤。适用于启用品质技能升级或按状态跳步的情况。");

                                        if (ImGui.Selectable($"加工连击（{Skills.RefinedTouch.NameOfAction()}路线）"))
                                        {
                                            step.ReplacementAction = Skills.TouchComboRefined;
                                            P.Config.Save();
                                        }

                                        ImGuiComponents.HelpMarker($"根据上一个技能，在{Skills.BasicTouch.NameOfAction()}和{Skills.RefinedTouch.NameOfAction()}之间交替执行。");

                                        ImGui.Separator();

                                        foreach (var opt in Enum.GetValues(typeof(Skills)).Cast<Skills>().OrderBy(y => y.NameOfAction()))
                                        {
                                            if (ImGui.Selectable(opt.NameOfAction()))
                                            {
                                                step.ReplacementAction = opt;
                                                P.Config.Save();
                                            }
                                        }

                                        ImGui.EndCombo();
                                    }
                                }
                            }
                            ImGui.EndChild();

                            if (ImGui.Button("删除技能（按住 Ctrl）") && ImGui.GetIO().KeyCtrl)
                            {
                                SelectedMacro.Steps.RemoveAt(selectedStepIndex);
                                P.Config.Save();
                                if (selectedStepIndex == SelectedMacro.Steps.Count)
                                    selectedStepIndex--;
                            }

                            if (ImGui.BeginCombo("###ReplaceAction", "替换技能"))
                            {
                                if (ImGui.Selectable($"Artisan 推荐技能"))
                                {
                                    step.Action = Skills.None;
                                    P.Config.Save();
                                }

                                ImGuiComponents.HelpMarker("使用适用的默认求解器提供推荐，普通配方使用普通求解器，专家配方使用专家求解器。");

                                if (ImGui.Selectable($"加工连击"))
                                {
                                    step.Action = Skills.TouchCombo;
                                    P.Config.Save();
                                }

                                ImGuiComponents.HelpMarker("根据实际使用的上一个技能，执行三段加工连击中的相应步骤。适用于启用品质技能升级或按状态跳步的情况。");

                                if (ImGui.Selectable($"加工连击（{Skills.RefinedTouch.NameOfAction()}路线）"))
                                {
                                    step.Action = Skills.TouchComboRefined;
                                    P.Config.Save();
                                }

                                ImGuiComponents.HelpMarker($"根据上一个技能，在{Skills.BasicTouch.NameOfAction()}和{Skills.RefinedTouch.NameOfAction()}之间交替执行。");

                                ImGui.Separator();

                                foreach (var opt in Enum.GetValues(typeof(Skills)).Cast<Skills>().OrderBy(y => y.NameOfAction()))
                                {
                                    if (ImGui.Selectable(opt.NameOfAction()))
                                    {
                                        step.Action = opt;
                                        P.Config.Save();
                                    }
                                }

                                ImGui.EndCombo();
                            }

                            ImGui.Text("调整技能顺序");
                            if (selectedStepIndex > 0)
                            {
                                ImGui.SameLine();
                                if (ImGuiComponents.IconButton(FontAwesomeIcon.ArrowUp))
                                {
                                    SelectedMacro.Steps.Reverse(selectedStepIndex - 1, 2);
                                    selectedStepIndex--;
                                    P.Config.Save();
                                }
                            }

                            if (selectedStepIndex < SelectedMacro.Steps.Count - 1)
                            {
                                ImGui.SameLine();
                                if (selectedStepIndex == 0)
                                {
                                    ImGui.Dummy(new Vector2(22));
                                    ImGui.SameLine();
                                }

                                if (ImGuiComponents.IconButton(FontAwesomeIcon.ArrowDown))
                                {
                                    SelectedMacro.Steps.Reverse(selectedStepIndex, 2);
                                    selectedStepIndex++;
                                    P.Config.Save();
                                }
                            }

                        }
                        ImGui.Columns(1);
                    }
                    else
                    {
                        ImGui.Text($"宏技能（每行一个技能）");
                        ImGuiComponents.HelpMarker("可直接粘贴游戏宏，也可每行填写一个技能。\n例如 /ac 作业 与单独一行“作业”等效。\n\n还可以使用 *（星号）、'Artisan 推荐技能' 或 'Artisan Recommendation' 插入推荐技能。");
                        ImGui.InputTextMultiline("###MacroEditor", ref _rawMacro, 10000000, new Vector2(ImGui.GetContentRegionAvail().X - 30f, ImGui.GetContentRegionAvail().Y - 30f));
                        if (ImGui.Button("保存"))
                        {
                            var steps = MacroUI.ParseMacro(_rawMacro);
                            if (steps.Count > 0 && !SelectedMacro.Steps.SequenceEqual(steps))
                            {
                                selectedStepIndex = steps.Count - 1;
                                SelectedMacro.Steps = steps;
                                P.Config.Save();
                                DuoLog.Information($"宏已更新");
                            }
                        }
                        ImGui.SameLine();
                        if (ImGui.Button("保存并关闭"))
                        {
                            var steps = MacroUI.ParseMacro(_rawMacro);
                            if (steps.Count > 0 && !SelectedMacro.Steps.SequenceEqual(steps))
                            {
                                selectedStepIndex = steps.Count - 1;
                                SelectedMacro.Steps = steps;
                                P.Config.Save();
                                DuoLog.Information($"宏已更新");
                            }

                            Raweditor = !Raweditor;
                        }
                        ImGui.SameLine();
                        if (ImGui.Button("关闭"))
                        {
                            Raweditor = !Raweditor;
                        }
                    }


                    ImGuiEx.LineCentered("MTimeHead", delegate
                    {
                        ImGuiEx.TextUnderlined($"预计宏时长");
                    });
                    ImGuiEx.LineCentered("MTimeArtisan", delegate
                    {
                        ImGuiEx.Text($"Artisan 宏 {MacroUI.GetMacroLength(SelectedMacro)} 秒");
                    });
                    ImGuiEx.LineCentered("MTimeTeamcraft", delegate
                    {
                        ImGuiEx.Text($"普通游戏宏 {MacroUI.GetTeamcraftMacroLength(SelectedMacro)} 秒");
                    });
                }
                else
                {
                    selectedStepIndex = -1;
                }
            }
            catch { }
        }

        private void OnCraftStarted(Lumina.Excel.Sheets.Recipe recipe, CraftState craft, StepState initialStep, bool trial) => IsOpen = false;
    }
}
