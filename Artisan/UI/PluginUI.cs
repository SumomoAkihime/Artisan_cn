using Artisan.Autocraft;
using Artisan.CraftingLists;
using Artisan.CraftingLogic;
using Artisan.FCWorkshops;
using Artisan.RawInformation;
using Artisan.RawInformation.Character;
using Artisan.UI.KTK;
using Artisan.UI.Tables;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Colors;
using Dalamud.Interface.Components;
using Dalamud.Interface.Utility.Raii;
using Dalamud.Interface.Windowing;
using ECommons;
using ECommons.Automation;
using ECommons.DalamudServices;
using ECommons.ExcelServices;
using ECommons.ImGuiMethods;
using ECommons.WindowsFormsReflector;
using Lumina.Excel.Sheets;
using PunishLib.ImGuiMethods;
using System;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using TerraFX.Interop.Windows;
using ThreadLoadImageHandler = ECommons.ImGuiMethods.ThreadLoadImageHandler;

namespace Artisan.UI
{
    unsafe internal class PluginUI : Window
    {
        public event EventHandler<bool>? CraftingWindowStateChanged;
        public ExpertSolverSettingsUI ExpertSettingsUI = new();
        public RaphaelCacheUI RaphaelCacheUI = new();

        private bool visible = false;
        public OpenWindow OpenWindow { get; set; }

        public bool Visible
        {
            get { return this.visible; }
            set { this.visible = value; }
        }

        private bool settingsVisible = false;
        public bool SettingsVisible
        {
            get { return this.settingsVisible; }
            set { this.settingsVisible = value; }
        }

        private bool craftingVisible = false;
        public bool CraftingVisible
        {
            get { return this.craftingVisible; }
            set { if (this.craftingVisible != value) CraftingWindowStateChanged?.Invoke(this, value); this.craftingVisible = value; }
        }

        public PluginUI() : base($"{P.Name} {P.GetType().Assembly.GetName().Version}###Artisan")
        {
            this.RespectCloseHotkey = false;
            this.SizeConstraints = new()
            {
                MinimumSize = new(250, 100),
                MaximumSize = new(9999, 9999)
            };
            this.TitleBarButtons.Add(new()
            {
                Icon = FontAwesomeIcon.Cog,
                ShowTooltip = () => ImGuiEx.SetTooltip("打开设置"),
                Click = (x) => P.PluginUi.IsOpen = true,
            });
            P.ws.AddWindow(this);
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

        public void Dispose()
        {

        }

        public override void Draw()
        {
            try
            {
                if (DalamudInfo.IsOnStaging())
                {
                    var scale = ImGui.GetIO().FontGlobalScale;
                    ImGui.GetIO().FontGlobalScale = scale * 1.5f;
                    using (var f = ImRaii.PushFont(ImGui.GetFont()))
                    {
                        ImGuiEx.TextWrapped($"你正在使用 Dalamud 测试版，遇到的问题可能由 Dalamud 的测试改动引起。Artisan 以 Dalamud 正式版为适配目标，相关问题进入正式版后才会考虑修复。");
                        ImGui.Separator();

                        ImGui.Spacing();
                        ImGui.GetIO().FontGlobalScale = scale;
                    }

                }
                var region = ImGui.GetContentRegionAvail();
                var itemSpacing = ImGui.GetStyle().ItemSpacing;

                var topLeftSideHeight = region.Y;

                ImGui.PushStyleVar(ImGuiStyleVar.CellPadding, new Vector2(5f.Scale(), 0));
                try
                {
                    ShowEnduranceMessage();

                    using (var table = ImRaii.Table($"ArtisanTableContainer", 2, ImGuiTableFlags.Resizable))
                    {
                        if (!table)
                            return;

                        ImGui.TableSetupColumn("##LeftColumn", ImGuiTableColumnFlags.WidthFixed, ImGui.GetWindowWidth() / 2);

                        ImGui.TableNextColumn();

                        var regionSize = ImGui.GetContentRegionAvail();

                        ImGui.PushStyleVar(ImGuiStyleVar.SelectableTextAlign, new Vector2(0.5f, 0.5f));
                        using (var leftChild = ImRaii.Child($"###ArtisanLeftSide", regionSize with { Y = topLeftSideHeight }, false, ImGuiWindowFlags.NoDecoration))
                        {
                            var imagePath = Path.Combine(Svc.PluginInterface.AssemblyLocation.DirectoryName!, "Images/artisan-icon.png");

                            if (ThreadLoadImageHandler.TryGetTextureWrap(imagePath, out var logo))
                            {
                                ImGuiEx.LineCentered("###ArtisanLogo", () =>
                                {
                                    ImGui.Image(logo.Handle, new(125f.Scale(), 125f.Scale()));
                                    if (ImGui.IsItemHovered())
                                    {
                                        ImGui.BeginTooltip();
                                        ImGui.Text($"你是第 69 位发现这个秘密的人，真不错！");
                                        ImGui.EndTooltip();
                                    }
                                });

                            }
                            ImGui.Spacing();
                            ImGui.Separator();

                            if (ImGui.Selectable("概览", OpenWindow == OpenWindow.Overview))
                            {
                                OpenWindow = OpenWindow.Overview;
                            }
                            ImGui.Spacing();
                            if (ImGui.Selectable("设置", OpenWindow == OpenWindow.Main))
                            {
                                OpenWindow = OpenWindow.Main;
                            }
                            ImGui.Spacing();
                            if (ImGui.Selectable("连续制作", OpenWindow == OpenWindow.Endurance))
                            {
                                OpenWindow = OpenWindow.Endurance;
                            }
                            ImGui.Spacing();
                            if (ImGui.Selectable("宏", OpenWindow == OpenWindow.Macro))
                            {
                                OpenWindow = OpenWindow.Macro;
                            }
                            if (P.Config.ExpertSolverConfig.EnableExpertProfiles)
                            {
                                ImGui.Spacing();
                                if (ImGui.Selectable("专家配方方案", OpenWindow == OpenWindow.ExpertProfiles))
                                {
                                    OpenWindow = OpenWindow.ExpertProfiles;
                                }
                            }
                            ImGui.Spacing();
                            if (ImGui.Selectable("Raphael 缓存", OpenWindow == OpenWindow.RaphaelCache))
                            {
                                OpenWindow = OpenWindow.RaphaelCache;
                            }
                            ImGui.Spacing();
                            if (ImGui.Selectable("配方批量设置", OpenWindow == OpenWindow.Assigner))
                            {
                                OpenWindow = OpenWindow.Assigner;
                            }
                            ImGui.Spacing();
                            if (ImGui.Selectable("制作列表", OpenWindow == OpenWindow.Lists))
                            {
                                OpenWindow = OpenWindow.Lists;
                            }
                            ImGui.Spacing();
                            if (ImGui.Selectable("列表生成器", OpenWindow == OpenWindow.SpecialList))
                            {
                                OpenWindow = OpenWindow.SpecialList;
                            }
                            ImGui.Spacing();
                            if (ImGui.Selectable("部队工房", OpenWindow == OpenWindow.FCWorkshop))
                            {
                                OpenWindow = OpenWindow.FCWorkshop;
                            }
                            ImGui.Spacing();
                            if (ImGui.Selectable("模拟器", OpenWindow == OpenWindow.Simulator))
                            {
                                OpenWindow = OpenWindow.Simulator;
                            }
                            ImGui.Spacing();
                            if (ImGui.Selectable("关于", OpenWindow == OpenWindow.About))
                            {
                                OpenWindow = OpenWindow.About;
                            }


#if DEBUG
                            drawDebugTab();
#else
                        if(GenericHelpers.IsKeyPressed(Keys.LControlKey) && GenericHelpers.IsKeyPressed(Keys.LShiftKey)) drawDebugTab();
#endif
                            void drawDebugTab()
                            {
                                ImGui.Spacing();
                                if (ImGui.Selectable("调试", OpenWindow == OpenWindow.Debug))
                                {
                                    OpenWindow = OpenWindow.Debug;
                                }
                                ImGui.Spacing();
                            }


                        }

                        ImGui.PopStyleVar();
                        ImGui.TableNextColumn();
                        using (var rightChild = ImRaii.Child($"###ArtisanRightSide", Vector2.Zero, false))
                        {
                            switch (OpenWindow)
                            {
                                case OpenWindow.Main:
                                    DrawMainWindow();
                                    break;
                                case OpenWindow.Endurance:
                                    Endurance.Draw();
                                    break;
                                case OpenWindow.Lists:
                                    CraftingListUI.Draw();
                                    break;
                                case OpenWindow.About:
                                    AboutTab.Draw("Artisan");
                                    break;
                                case OpenWindow.Debug:
                                    DebugTab.Draw();
                                    break;
                                case OpenWindow.Macro:
                                    MacroUI.Draw();
                                    break;
                                case OpenWindow.ExpertProfiles:
                                    ExpertProfilesUI.Draw();
                                    break;
                                case OpenWindow.RaphaelCache:
                                    RaphaelCacheUI.Draw();
                                    break;
                                case OpenWindow.Assigner:
                                    AssignerUI.Draw();
                                    break;
                                case OpenWindow.FCWorkshop:
                                    FCWorkshopUI.Draw();
                                    break;
                                case OpenWindow.SpecialList:
                                    SpecialLists.Draw();
                                    break;
                                case OpenWindow.Overview:
                                    DrawOverview();
                                    break;
                                case OpenWindow.Simulator:
                                    SimulatorUI.Draw();
                                    break;
                                case OpenWindow.None:
                                    break;
                                default:
                                    break;
                            }
                            ;
                        }
                    }
                }
                catch (Exception ex)
                {
                    ex.Log();
                }
                ImGui.PopStyleVar();
            }
            catch { }
        }

        private void DrawOverview()
        {
            var imagePath = Path.Combine(Svc.PluginInterface.AssemblyLocation.DirectoryName!, "Images/artisan.png");

            if (ThreadLoadImageHandler.TryGetTextureWrap(imagePath, out var logo))
            {
                ImGuiEx.LineCentered("###ArtisanTextLogo", () =>
                {
                    ImGui.Image(logo.Handle, new Vector2(logo.Width, 100f.Scale()));
                });
            }

            ImGuiEx.LineCentered("###ArtisanOverview", () =>
            {
                ImGuiEx.TextUnderlined("Artisan 概览");
            });
            ImGui.Spacing();

            ImGuiEx.TextWrapped($"感谢你下载这个制作插件。我从 2022 年 6 月起一直开发 Artisan，它是我最倾注心血的插件作品。");
            ImGui.Spacing();
            ImGuiEx.TextWrapped($"开始使用前，先了解一下插件的工作方式。掌握几个关键功能后，Artisan 就很容易上手了。");

            ImGui.Spacing();
            ImGuiEx.LineCentered("###ArtisanModes", () =>
            {
                ImGuiEx.TextUnderlined("制作模式");
            });
            ImGui.Spacing();

            ImGuiEx.TextWrapped($"Artisan 的“自动执行技能模式”会按照推荐结果，替你执行相应技能。" +
                                " 默认以游戏允许的最快速度执行，比普通宏更快。" +
                                " 这一过程遵守游戏的技能执行限制，你也可以自行设置延迟。" +
                                " 启用该功能只影响技能执行方式，推荐技能的计算方式由求解器决定。");

            var automode = Path.Combine(Svc.PluginInterface.AssemblyLocation.DirectoryName!, "Images/AutoMode.png");

            if (ThreadLoadImageHandler.TryGetTextureWrap(automode, out var example))
            {
                ImGuiEx.LineCentered("###AutoModeExample", () =>
                {
                    ImGui.Image(example.Handle, new Vector2(example.Width, example.Height));
                });
            }

            ImGuiEx.TextWrapped($"未启用自动模式时，可以使用“半手动模式”和“全手动模式”。" +
                                $" 开始制作后，会弹出半手动模式的小窗口。");

            var craftWindowExample = Path.Combine(Svc.PluginInterface.AssemblyLocation.DirectoryName!, "Images/ThemeCraftingWindowExample.png");

            if (ThreadLoadImageHandler.TryGetTextureWrap(craftWindowExample, out example))
            {
                ImGuiEx.LineCentered("###CraftWindowExample", () =>
                {
                    ImGui.Image(example.Handle, new Vector2(example.Width, example.Height));
                });
            }

            ImGuiEx.TextWrapped($"点击“执行推荐技能”按钮，即可让插件执行当前推荐的技能。" +
                $" 半手动模式需要逐步点击执行按钮，省去了在热键栏中寻找技能的操作。" +
                $" 全手动模式则由你照常点击热键栏上的技能。" +
                $" Artisan 默认会高亮热键栏中的推荐技能，你可以在设置中关闭此功能。");

            var outlineExample = Path.Combine(Svc.PluginInterface.AssemblyLocation.DirectoryName!, "Images/OutlineExample.png");

            if (ThreadLoadImageHandler.TryGetTextureWrap(outlineExample, out example))
            {
                ImGuiEx.LineCentered("###OutlineExample", () =>
                {
                    ImGui.Image(example.Handle, new Vector2(example.Width, example.Height));
                });
            }

            ImGui.Spacing();
            ImGuiEx.LineCentered("###ArtisanSuggestions", () =>
            {
                ImGuiEx.TextUnderlined("求解器与宏");
            });
            ImGui.Spacing();

            ImGuiEx.TextWrapped($"Artisan 默认会推荐下一步制作技能。求解器仍有局限，制作时也需要配备合适的装备。" +
                $"启用 Artisan 后即可使用此功能。" +
                $"\r\n\r\n" +
                $"如果默认求解器无法完成某个配方，可以自行创建宏，用宏中的步骤提供技能推荐。" +
                $"Artisan 宏没有长度限制，可以按游戏允许的最快速度执行，还提供了可随时调整的额外选项。");

            ImGui.Spacing();
            ImGuiEx.TextUnderlined($"点击这里打开宏菜单。");
            if (ImGui.IsItemHovered())
            {
                ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
            }
            if (ImGui.IsItemClicked())
            {
                OpenWindow = OpenWindow.Macro;
            }
            ImGui.Spacing();
            ImGuiEx.TextWrapped($"创建宏后，需要将其分配给配方。可通过配方窗口的下拉框完成分配。该窗口默认附着在游戏制作笔记的右上方，也可以在设置中取消附着。");


            var recipeWindowExample = Path.Combine(Svc.PluginInterface.AssemblyLocation.DirectoryName!, "Images/RecipeWindowExample.png");

            if (ThreadLoadImageHandler.TryGetTextureWrap(recipeWindowExample, out example))
            {
                ImGuiEx.LineCentered("###RecipeWindowExample", () =>
                {
                    ImGui.Image(example.Handle, new Vector2(example.Width, example.Height));
                });
            }


            ImGuiEx.TextWrapped($"从下拉框中选择已创建的宏。" +
                $"制作该物品时，将按宏的内容推荐技能。");


            ImGui.Spacing();
            ImGuiEx.LineCentered("###Endurance", () =>
            {
                ImGuiEx.TextUnderlined("连续制作");
            });
            ImGui.Spacing();

            ImGuiEx.TextWrapped($"Artisan 的“连续制作模式”会反复尝试制作同一种物品。" +
                $"在游戏制作笔记中选择配方后，启用连续制作即可。" +
                $"角色会持续制作该物品，直到材料耗尽或达到设定次数。" +
                $"\r\n\r\n" +
                $"连续制作还可以在两次制作之间管理食物、药品、指南、装备修理和魔晶石精制。" +
                $"此处的修理功能仅支持使用暗物质自行修理，不支持修理 NPC。");

            ImGui.Spacing();
            ImGuiEx.TextUnderlined($"点击这里打开连续制作菜单。");
            if (ImGui.IsItemHovered())
            {
                ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
            }
            if (ImGui.IsItemClicked())
            {
                OpenWindow = OpenWindow.Endurance;
            }

            ImGui.Spacing();
            ImGuiEx.LineCentered("###Lists", () =>
            {
                ImGuiEx.TextUnderlined("制作列表");
            });
            ImGui.Spacing();

            ImGuiEx.TextWrapped($"Artisan 可以创建物品列表，并按照列表顺序自动制作。" +
                $"制作列表提供了多种工具，帮助你完成从原材料到最终成品的整个制作流程。" +
                $"还支持与 Teamcraft 之间导入和导出列表。");

            ImGui.Spacing();
            ImGuiEx.TextUnderlined($"点击这里打开制作列表菜单。");
            if (ImGui.IsItemHovered())
            {
                ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
            }
            if (ImGui.IsItemClicked())
            {
                OpenWindow = OpenWindow.Lists;
            }

            ImGui.Spacing();
            ImGuiEx.LineCentered("###Questions", () =>
            {
                ImGuiEx.TextUnderlined("有疑问？");
            });
            ImGui.Spacing();

            ImGuiEx.TextWrapped($"如果这里没有解答你的问题，可以前往我们的");
            ImGui.SameLine(ImGui.GetCursorPosX(), 1.5f);
            ImGuiEx.TextUnderlined($"Discord 服务器提问。");
            if (ImGui.IsItemHovered())
            {
                ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
                if (ImGui.IsItemClicked())
                {
                    Util.OpenLink("https://discord.gg/Zzrcc8kmvy");
                }
            }

            ImGuiEx.TextWrapped($"也可以前往我们的");
            ImGui.SameLine(ImGui.GetCursorPosX(), 2f);
            ImGuiEx.TextUnderlined($"GitHub 页面提交问题。");
            if (ImGui.IsItemHovered())
            {
                ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);

                if (ImGui.IsItemClicked())
                {
                    Util.OpenLink("https://github.com/PunishXIV/Artisan");
                }
            }

        }

        public static void DrawMainWindow()
        {
            ImGui.TextWrapped($"在这里调整 Artisan 的设置。部分设置也可以在制作过程中切换。");
            ImGui.TextWrapped($"如需使用手动推荐技能高亮，请将所有已解锁的制作技能放到可见的热键栏上。");
            bool autoEnabled = P.Config.AutoMode;
            int maxQuality = P.Config.MaxPercentage;
            bool useSpecialist = P.Config.UseSpecialist;
            //bool showEHQ = P.Config.ShowEHQ;
            //bool useSimulated = P.Config.UseSimulatedStartingQuality;

            bool changed = false;

            ImGui.Dummy(new Vector2(0, 5f));
            ImGui.Separator();
            ImGui.Dummy(new Vector2(0, 5f));

            if (ImGui.CollapsingHeader("通用设置"))
            {
                ImGui.Indent();

                ImGui.Dummy(new Vector2(0, 2f));
                ImGui.TextWrapped($"自动执行模式");
                ImGui.Dummy(new Vector2(0, 2f));
                ImGui.Indent();

                if (ImGui.Checkbox("自动执行推荐技能", ref autoEnabled))
                {
                    P.Config.AutoMode = autoEnabled;
                    P.Config.Save();
                }
                ImGuiComponents.HelpMarker($"自动使用每个推荐技能。");

                if (autoEnabled)
                {
                    ImGui.Indent();
                    changed |= ImGui.Checkbox($"模拟游戏宏延迟", ref P.Config.ReplicateMacroDelay);
                    ImGuiComponents.HelpMarker("按游戏宏中的 <wait.2> 或 <wait.3> 延迟执行技能。关闭后可手动设置每个技能的执行间隔。");

                    if (!P.Config.ReplicateMacroDelay)
                    {
                        var delay = P.Config.AutoDelay;
                        ImGui.PushItemWidth(250);
                        if (ImGui.SliderInt("执行延迟（毫秒）###ActionDelay", ref delay, 0, 1000))
                        {
                            if (delay < 0) delay = 0;
                            if (delay > 1000) delay = 1000;

                            P.Config.AutoDelay = delay;
                            P.Config.Save();
                        }
                    }
                    ImGui.Unindent();
                }

                ImGui.Unindent();
                ImGui.Dummy(new Vector2(0, 2f));
                ImGui.TextWrapped($"消耗品");
                ImGui.Dummy(new Vector2(0, 2f));
                ImGui.Indent();

                changed |= ImGui.Checkbox("强制使用消耗品", ref P.Config.AbortIfNoFoodPot);
                ImGuiComponents.HelpMarker("必须备有所设置的食物、指南和药品，缺少时将停止制作。");

                changed |= ImGui.Checkbox("练习制作时使用消耗品", ref P.Config.UseConsumablesTrial);
                changed |= ImGui.Checkbox("简易制作时使用消耗品", ref P.Config.UseConsumablesQuickSynth);

                ImGui.SetNextItemWidth(32f.Scale());
                if (ImGui.InputInt("职业等级超过配方等级以下数值时停用消耗品", ref P.Config.ConsumableLevelGapDifference))
                {
                    if (P.Config.ConsumableLevelGapDifference < 0)
                        P.Config.ConsumableLevelGapDifference = 0;

                    P.Config.Save();
                }

                StringBuilder helper = new("以下职业制作低于对应等级的配方时，将不使用消耗品。\n\n");
                for (uint i = (uint)Job.CRP; i <= (uint)Job.ALC; i++)
                {
                    var j = Svc.Data.GetExcelSheet<ClassJob>().GetRow(i).Abbreviation.ToString().ToUpper();
                    var l = CharacterInfo.JobLevel((Job)i);
                    var d = Math.Max(1, l - P.Config.ConsumableLevelGapDifference);
                    helper.Append($"{j} - {d}\n");
                }
                var maxLevel = Svc.Data.GetExcelSheet<RecipeLevelTable>().Max(x => x.ClassJobLevel);
                ImGuiComponents.HelpMarker($"设为 {maxLevel} 可关闭此限制。\r\n{helper}");

                if (ImGui.CollapsingHeader("默认消耗品"))
                {
                    ImGui.Indent();
                    changed |= P.Config.DefaultConsumables.DrawFood();
                    changed |= P.Config.DefaultConsumables.DrawPotion();
                    changed |= P.Config.DefaultConsumables.DrawManual();
                    changed |= P.Config.DefaultConsumables.DrawSquadronManual();
                    ImGui.Unindent();
                }

                ImGui.Unindent();
                ImGui.Dummy(new Vector2(0, 2f));
                ImGui.TextWrapped($"修理");
                ImGui.Dummy(new Vector2(0, 2f));
                ImGui.Indent();

                changed |= ImGui.Checkbox($"优先使用 NPC 修理", ref P.Config.PrioritizeRepairNPC);
                ImGuiComponents.HelpMarker("附近有修理 NPC 时优先向其修理。未找到 NPC 且具备所需修理等级时，会尝试自行修理。");

                changed |= ImGui.Checkbox($"无法修理时关闭连续制作", ref P.Config.DisableEnduranceNoRepair);
                ImGuiComponents.HelpMarker($"连续制作会在完成一次制作后继续制作同一物品，对应“制作指定次数”功能。");

                changed |= ImGui.Checkbox($"无法修理时暂停制作列表", ref P.Config.DisableListsNoRepair);

                ImGui.Unindent();
                ImGui.Dummy(new Vector2(0, 2f));
                ImGui.TextWrapped($"声音");
                ImGui.Dummy(new Vector2(0, 2f));
                ImGui.Indent();

                changed |= ImGui.Checkbox("连续制作完成后播放提示音", ref P.Config.PlaySoundFinishEndurance);
                changed |= ImGui.Checkbox("制作列表完成后播放提示音", ref P.Config.PlaySoundFinishList);
                changed |= ImGui.Checkbox("发生错误时播放提示音", ref P.Config.PlaySoundError);

                if (P.Config.PlaySoundFinishEndurance || P.Config.PlaySoundFinishList || P.Config.PlaySoundError)
                {
                    ImGui.PushItemWidth(250);
                    changed |= ImGui.SliderFloat("音量", ref P.Config.SoundVolume, 0f, 1f, "%.2f");
                }

                ImGui.Unindent();
                ImGui.Dummy(new Vector2(0, 2f));
                ImGui.TextWrapped($"其他");
                ImGui.Dummy(new Vector2(0, 2f));
                ImGui.Indent();

                changed |= ImGui.Checkbox("任务搜索器匹配成功时关闭连续制作并暂停列表", ref P.Config.RequestToStopDuty);

                if (P.Config.RequestToStopDuty)
                {
                    changed |= ImGui.Checkbox("任务结束后恢复连续制作和列表", ref P.Config.RequestToResumeDuty);

                    if (P.Config.RequestToResumeDuty)
                    {
                        ImGui.PushItemWidth(250);
                        changed |= ImGui.SliderInt("恢复前等待时间（秒）", ref P.Config.RequestToResumeDelay, 5, 60);
                    }
                }

                changed |= ImGui.Checkbox("关闭特殊配方所需物品的自动装备", ref P.Config.DontEquipItems);
                ImGuiComponents.HelpMarker("例如鸟人族任务和晓月之终辉制作工具的配方。");

                ImGui.Dummy(new Vector2(0, 5f));
                if (ImGuiEx.ButtonCtrl("重置所有宇宙探索配方设置"))
                {
                    var copy = P.Config.RecipeConfigs;
                    foreach (var c in copy)
                    {
                        if (Svc.Data.GetExcelSheet<Recipe>().GetRow(c.Key).Number == 0)
                            P.Config.RecipeConfigs.Remove(c.Key);
                    }
                    P.Config.Save();
                }

                ImGui.Unindent();

                ImGui.Unindent();
                ImGui.Dummy(new Vector2(0, 10f));
            }

            if (ImGui.CollapsingHeader("宏设置"))
            {
                ImGui.Dummy(new Vector2(0, 2f));
                ImGui.Indent();

                changed |= ImGui.Checkbox("技能无法使用时跳过当前宏步骤", ref P.Config.SkipMacroStepIfUnable);
                changed |= ImGui.Checkbox($"宏结束后禁止 Artisan 自动求解", ref P.Config.DisableMacroArtisanRecommendation);
                ImGuiComponents.HelpMarker($"仅在宏未完成制作时生效。Artisan 会根据配方使用普通或专家求解器。");

                ImGui.Unindent();
                ImGui.Dummy(new Vector2(0, 10f));
            }

            if (ImGui.CollapsingHeader("普通配方求解器设置"))
            {
                string ProgressString = LuminaSheets.AddonSheet[213].Text.ToString();
                string QualityString = LuminaSheets.AddonSheet[216].Text.ToString();
                string ConditionString = LuminaSheets.AddonSheet[215].Text.ToString();

                ImGui.Indent();

                ImGui.Dummy(new Vector2(0, 2f));
                ImGui.TextWrapped($"技能使用");
                ImGui.Dummy(new Vector2(0, 2f));
                ImGui.Indent();

                P.PluginUi.ExpertSettingsUI.DrawIconText("当{0}满足以下条件时强制使用 [s!TricksOfTrade]", [ConditionString.ToLower()]);
                P.PluginUi.ExpertSettingsUI.HelpMarkerWithIcons(["在对应的{0}下，优先使用 [s!TricksOfTrade]。", "仅在原本会使用 [s!PreciseTouch] 或 [s!IntensiveSynthesis] 时触发。", "其他情况下，求解器仍会在收益最优时使用 [s!TricksOfTrade]。"], [ConditionString.ToLower()]);
                ImGui.Indent();
                changed |= P.PluginUi.ExpertSettingsUI.CheckboxWithIcons("useTricksGood", ref P.Config.UseTricksGood, "[c!Good]");
                changed |= P.PluginUi.ExpertSettingsUI.CheckboxWithIcons("useTricksExcellent", ref P.Config.UseTricksExcellent, "[c!Excellent]");
                ImGui.Unindent();

                changed |= ImGui.Checkbox("使用专家技能", ref P.Config.UseSpecialist);
                P.PluginUi.ExpertSettingsUI.HelpMarkerWithIcons(["当前职业为能工巧匠专家时，会消耗制作专用图纸。", "在原本使用 [s!Observe] 时使用 [s!CarefulObservation]。", "使用 [s!HeartAndSoul] 提前施放 [s!PreciseTouch]。"]);

                changed |= P.PluginUi.ExpertSettingsUI.CheckboxWithIcons("useQualityStarter", ref P.Config.UseQualityStarter, "以 [s!Reflect] 起手");
                P.PluginUi.ExpertSettingsUI.HelpMarkerWithIcons(["通常更适合耐久较低的配方。", "关闭后，以 [s!MuscleMemory] 起手。"]);

                //if (ImGui.Checkbox("Low Stat Mode", ref P.Config.LowStatsMode))
                //    P.Config.Save();
                //ImGuiComponents.HelpMarker("This swaps out Waste Not II & Groundwork for Prudent Synthesis");

                ImGui.Dummy(new Vector2(0, 2f));
                P.PluginUi.ExpertSettingsUI.DrawIconText("{0}层数不超过此值时使用 [s!PreparatoryTouch]", [Buffs.InnerQuiet.NameOfBuff()]);
                ImGuiComponents.HelpMarker($"降低此值有助于节省制作力。");
                ImGui.PushItemWidth(250);
                changed |= ImGui.SliderInt($"###MaxIQStacksPrepTouch", ref P.Config.MaxIQPrepTouch, 0, 10);

                ImGui.Unindent();
                ImGui.Dummy(new Vector2(0, 2f));
                ImGui.TextWrapped($"{QualityString}");
                ImGui.Dummy(new Vector2(0, 2f));
                ImGui.Indent();

                ImGui.TextWrapped($"非收藏品配方的目标{QualityString.ToLower()}");
                ImGuiComponents.HelpMarker($"品质达到此百分比后，普通求解器将专注提升进展。");
                ImGui.PushItemWidth(250);
                changed |= ImGui.SliderInt("###SliderMaxQuality", ref P.Config.MaxPercentage, 0, 100, $"%d%%");

                ImGui.Dummy(new Vector2(0, 2f));
                ImGui.TextWrapped($"收藏品的{QualityString}目标档位");
                ImGuiComponents.HelpMarker($"达到此档位后，求解器将停止提升{QualityString.ToLower()}。各配方的具体档位数值有所不同。");

                if (ImGui.RadioButton($"第一档", P.Config.SolverCollectibleMode == 1))
                {
                    P.Config.SolverCollectibleMode = 1;
                    P.Config.Save();
                }
                ImGui.SameLine();
                if (ImGui.RadioButton($"第二档", P.Config.SolverCollectibleMode == 2))
                {
                    P.Config.SolverCollectibleMode = 2;
                    P.Config.Save();
                }
                ImGui.SameLine();
                if (ImGui.RadioButton($"第三档", P.Config.SolverCollectibleMode == 3))
                {
                    P.Config.SolverCollectibleMode = 3;
                    P.Config.Save();
                }
                ImGui.SameLine();
                if (ImGui.RadioButton($"最高", P.Config.SolverCollectibleMode == 4))
                {
                    P.Config.SolverCollectibleMode = 4;
                    P.Config.Save();
                }

                ImGui.Dummy(new Vector2(0, 2f));
                var thresholdImg = Path.Combine(Svc.PluginInterface.AssemblyLocation.DirectoryName!, "Images/CollectableThresholds.png");
                if (ThreadLoadImageHandler.TryGetTextureWrap(thresholdImg, out var img))
                {
                    ImGui.Image(img.Handle, new Vector2(img.Width, img.Height));
                }

                ImGui.Unindent();
                ImGui.Dummy(new Vector2(0, 2f));
                ImGui.TextWrapped($"宇宙探索");
                ImGui.Dummy(new Vector2(0, 2f));
                ImGui.Indent();

                ImGui.PushItemWidth(250);
                changed |= P.PluginUi.ExpertSettingsUI.SliderIntWithIcons("MaxMaterialMiracles", ref P.Config.MaxMaterialMiracles, 0, 3, "每次制作最多使用 [s!MaterialMiracle] 的次数");
                ImGuiComponents.HelpMarker($"增益持续期间会切换为专家求解器。该增益按时间持续，模拟普通配方时会根据各技能的动画时长估算持续步数。");
                if (P.Config.MaxMaterialMiracles > 0)
                {
                    ImGui.PushItemWidth(250);
                    changed |= ImGui.SliderInt($"经过此步数后使用###MinimumStepsBeforeMiracle", ref P.Config.MinimumStepsBeforeMiracle, 0, 20);
                }

                ImGui.Unindent();

                ImGui.Unindent();
                ImGui.Dummy(new Vector2(0, 10f));
            }

            bool openExpert = false;
            if (ImGui.CollapsingHeader("专家配方求解器设置"))
            {
                openExpert = true;
                if (P.PluginUi.ExpertSettingsUI.expertIcon is not null)
                {
                    ImGui.SameLine();
                    ImGui.Image(P.PluginUi.ExpertSettingsUI.expertIcon.Handle, new(P.PluginUi.ExpertSettingsUI.expertIcon.Width * ImGuiHelpers.GlobalScale, ImGui.GetItemRectSize().Y), new(0, 0), new Vector2(1, 1), new(0.94f, 0.57f, 0f, 1f));
                }
                if (P.PluginUi.ExpertSettingsUI.DrawGlobalSettings(P.Config.ExpertSolverConfig))
                    P.Config.Save();
            }
            if (!openExpert)
            {
                if (P.PluginUi.ExpertSettingsUI.expertIcon is not null)
                {
                    ImGui.SameLine();
                    ImGui.Image(P.PluginUi.ExpertSettingsUI.expertIcon.Handle, new(P.PluginUi.ExpertSettingsUI.expertIcon.Width * ImGuiHelpers.GlobalScale, ImGui.GetItemRectSize().Y), new(0, 0), new Vector2(1, 1), new(0.94f, 0.57f, 0f, 1f));
                }
            }

            if (ImGui.CollapsingHeader("Raphael 求解器设置"))
            {
                if (P.Config.RaphaelSolverConfig.Draw())
                    P.Config.Save();
            }

            using (ImRaii.Disabled())
            {
                if (ImGui.CollapsingHeader("脚本求解器设置（当前已停用）"))
                {
                    if (P.Config.ScriptSolverConfig.Draw())
                        P.Config.Save();
                }
            }
            if (ImGui.CollapsingHeader("界面设置"))
            {
                ImGui.Indent();

                ImGui.Dummy(new Vector2(0, 2f));
                ImGui.TextWrapped($"通用");
                ImGui.Dummy(new Vector2(0, 2f));
                ImGui.Indent();

                changed |= ImGui.Checkbox("关闭热键栏技能高亮", ref P.Config.DisableHighlightedAction);
                ImGuiComponents.HelpMarker("手动操作时，用于标记热键栏推荐技能的高亮框。");

                changed |= ImGui.Checkbox($"关闭推荐技能浮动提示", ref P.Config.DisableToasts);
                ImGuiComponents.HelpMarker("每次推荐新技能时显示的弹出提示。");

                changed |= ImGui.Checkbox($"使用“执行后续指定数量技能”按钮", ref P.Config.UseDoNextX);
                ImGuiComponents.HelpMarker("关闭自动执行模式时，可以排队执行指定数量的后续技能，操作方式类似宏。");

                if (P.Config.UseDoNextX)
                {
                    ImGui.Indent();
                    ImGui.PushItemWidth(50);
                    changed |= ImGui.InputInt($"排队执行的技能数量", ref P.Config.DoNextXAmount);
                    ImGui.Unindent();
                }

                changed |= ImGui.Checkbox("禁用自定义主题", ref P.Config.DisableTheme);
                ImGui.SameLine();
                if (IconButtons.IconTextButton(FontAwesomeIcon.Clipboard, "复制主题"))
                {
                    ImGui.SetClipboardText("DS1H4sIAAAAAAAACq1YS3PbNhD+Kx2ePR6AeJG+xXYbH+KOJ3bHbW60REusaFGlKOXhyX/v4rEACEqumlY+ECD32/cuFn7NquyCnpOz7Cm7eM1+zy5yvfnDPL+fZTP4at7MHVntyMi5MGTwBLJn+HqWLZB46Ygbx64C5kQv/nRo8xXQ3AhZZRdCv2jdhxdHxUeqrJO3Ftslb5l5u/Fa2rfEvP0LWBkBPQiSerF1Cg7wApBn2c5wOMv2juNn9/zieH09aP63g+Kqyr1mI91mHdj5mj3UX4bEG+b5yT0fzRPoNeF1s62e2np+EuCxWc+7z5cLr1SuuCBlkTvdqBCEKmaQxCHJeZmXnFKlgMHVsmnnEZ5IyXMiFUfjwt6yCHvDSitx1212m4gHV0QURY4saMEYl6Q4rsRl18/rPuCZQ+rFJxeARwyAJb5fVmD4NBaJEK3eL331UscuAgflOcY0J5zLUioHpHmhCC0lCuSBwU23r3sfF/0N0wKdoxcGFqHezYZmHypJIkgiSCJIalc8NEM7Utb6ErWlwngt9aUoFRWSB3wilRUl5SRwISUFvhJt9lvDrMgLIjgLzK66tq0228j0H+R3W693l1UfmUd9kqA79MKn9/2sB9lPI8hbofb073vdh1BbQYRgqKzfGbTfTWVqHmnMOcXUpI6BXhzGJjEQCNULmy4x9GpZz1a3Vb8KqaIDz4RPVGZin6dlZPKDSS29baAyRqYfzVGnr0ekaaowTbEw9MLjLnfD0GGT1unHSSlKr2lRyqLA2qU5ESovi6m+lkvqYiZ1/ygxyqrgjDKF8Yr2lp1pd4R7dokhvOBUQk37TCVKQbX4TMVtyuymruKWJCURVEofClYWbNpWCQfFifDwsWnYyXXS8ZxDOI+H0uLToPzrhKg3VV8N3amt1dP/t5goW/E85pg2pB8N8sd623yr3/dNOPYVstELg9cLA8zFCJKapQpEYkPVi9CMA/L/Uv8hrk1hmg9WKKMQXyIxnGFrm6i06MkhBHlIiQ8rI0xx4k/rsLWBsWpbTmmhqFIypcvUHTRgQ859V/bbKaPf1s/dbBcfD0R6NnCWwg/dS3lB4MfQMSrnCY9EK8qEw9uUl4YdHjRQRVFTuu5mq2a9uOvrfVOH0SDHqtXxMjDfi1RA/fyyGb7G5y5KdJg8EnTXdsOHZl1vQyJJQrlCQTDsEBi80HdhO+VwrEP48hwdTRp202yHbgGzhRfu03/UCA4gjglDd44mUT2D2i4UH9coSy8mfjEYN54NfbcOOIZnn15M7YqAH5rFEmdl3eJ8r0N5E9zH0fz71nQQyN+1/zSP6yR2A/l93dazoY6n5DdyiumWc91Xi+u+2zxU/aI+Jipq2QD5tdrfgO3t2P5jcqz9gLEXAEjgFHzcMJUgr5uXyDQsNSxZtCvX81s3r1qLOw0EztC3ORiEs4vssu9W9fqn2263HqpmncFF016PqklGjh1kjQ2NUyUJH08mcIk9gSrqn+jg0XFoqeqTrmDPwQv+PDEr6wl3oljaxcRSRTCyMc/lJJ/lAcnNhMr3WWZ+ES3exrXE+HJ2yNOrowkb97A2cExdXcrYjaFToVDfGSMqnCaDa0pi/vzNMyLG/wQEyzmzfhx7KAwJUn93Fz6v5shD8B+DRAG4Oh+QHYapovAd3/OEQzuiDSdE4c8wjJHh7iiBFFozvP3+NxT8RWGlEQAA");
                    Notify.Success("主题已复制到剪贴板");
                }

                ImGui.Unindent();
                ImGui.Dummy(new Vector2(0, 2f));
                ImGui.TextWrapped($"Artisan 窗口");
                ImGui.Dummy(new Vector2(0, 2f));
                ImGui.Indent();

                changed |= ImGui.Checkbox("将迷你菜单附着到制作笔记", ref P.Config.LockMiniMenuR);

                ImGui.Indent();
                if (!P.Config.LockMiniMenuR)
                {
                    changed |= ImGui.Checkbox($"锁定迷你菜单当前位置", ref P.Config.PinMiniMenu);
                }
                if (ImGui.Button("重置迷你菜单位置"))
                {
                    AtkResNodeFunctions.ResetPosition = true;
                }
                ImGui.Unindent();

                changed |= ImGui.Checkbox("隐藏迷你菜单的模拟结果", ref P.Config.HideRecipeWindowSimulator);

                changed |= ImGui.Checkbox($"隐藏任务助手", ref P.Config.HideQuestHelper);
                ImGuiComponents.HelpMarker("任务助手可以打开任务配方、说出任务要求的短语，或执行指定情感动作。仅在接取相应任务时显示。");

                ImGui.Unindent();
                ImGui.Dummy(new Vector2(0, 2f));
                ImGui.TextWrapped($"原生游戏界面");
                ImGui.Dummy(new Vector2(0, 2f));
                ImGui.Indent();

                changed |= ImGui.Checkbox($"扩展制作笔记搜索栏", ref P.Config.ReplaceSearch);
                ImGuiComponents.HelpMarker($"扩展制作笔记搜索栏并即时显示结果。点击结果即可在制作笔记中打开配方。");

                //changed |= ImGui.Checkbox("在制作笔记中使用原生批量制作按钮", ref P.Config.UseNativeButtons);
                //ImGuiComponents.HelpMarker("使用游戏原生界面样式显示指定次数制作按钮。");

                changed |= ImGui.Checkbox("在制作笔记中显示练级分类完成度", ref P.Config.ShowLevelingRecipeProgress);
                ImGuiComponents.HelpMarker("显示各练级分类已完成的配方数量，全部完成时显示勾选标记。");
                changed |= ImGui.Checkbox("在制作笔记中显示其他分类完成度", ref P.Config.ShowOtherRecipeProgress);
                ImGuiComponents.HelpMarker("显示家具和庭具分类的配方完成数量，全部完成时显示勾选标记。这些分类原本也有完成标记，但不直接关联成就。");

                changed |= ImGui.Checkbox("关闭右键菜单选项", ref P.Config.HideContextMenus);
                ImGuiComponents.HelpMarker("Artisan 在右键点击配方或物品时添加的菜单选项，手柄对应方块键。");

                if (!P.Config.HideContextMenus)
                {
                    ImGui.Indent();
                    ImGui.PushItemWidth(50);
                    if (ImGui.InputInt("通过右键菜单添加物品时的默认次数", ref P.Config.ContextMenuLoops))
                    {
                        if (P.Config.ContextMenuLoops <= 0)
                            P.Config.ContextMenuLoops = 1;

                        P.Config.Save();
                    }
                    ImGui.Unindent();
                }

                ImGui.Unindent();
                ImGui.Dummy(new Vector2(0, 2f));
                ImGui.TextWrapped($"其他插件");
                ImGui.Dummy(new Vector2(0, 2f));
                ImGui.Indent();

                changed |= ImGui.Checkbox("禁用制作列表的 Allagan Tools 联动", ref P.Config.DisableAllaganTools);

                ImGui.Unindent();
                ImGui.Dummy(new Vector2(0, 2f));
                ImGui.TextWrapped($"模拟器界面");
                ImGuiComponents.HelpMarker("这些设置适用于 Artisan 的“模拟器”页面。");
                ImGui.Dummy(new Vector2(0, 2f));
                ImGui.Indent();

                ImGui.PushItemWidth(250);
                changed |= ImGui.SliderFloat("模拟器技能图标大小", ref P.Config.SimulatorActionSize, 5f, 70f);
                ImGuiComponents.HelpMarker("调整模拟器中技能图标的缩放比例。");

                changed |= ImGui.Checkbox("手动模式中启用悬停预览", ref P.Config.SimulatorHoverMode);
                changed |= ImGui.Checkbox($"手动模式中隐藏技能说明", ref P.Config.DisableSimulatorActionTooltips);

                ImGui.Unindent();

                ImGui.Unindent();
                ImGui.Dummy(new Vector2(0, 10f));
            }

            if (ImGui.CollapsingHeader("列表设置"))
            {
                ImGui.Dummy(new Vector2(0, 2f));
                ImGui.TextWrapped($"创建制作列表时将自动应用这些设置。");

                ImGui.Indent();

                ImGui.Dummy(new Vector2(0, 2f));
                ImGui.TextWrapped($"通用");
                ImGui.Dummy(new Vector2(0, 2f));
                ImGui.Indent();

                changed |= ImGui.Checkbox("跳过已有足够数量的物品", ref P.Config.DefaultListSkip);
                changed |= ImGui.Checkbox("新添加的物品默认使用简易制作", ref P.Config.DefaultListQuickSynth);
                changed |= ImGui.Checkbox("数量变更后自动调整所有中间素材", ref P.Config.DefaultAdjustQuantities);
                changed |= ImGui.Checkbox("添加物品后重置“添加次数”", ref P.Config.ResetTimesToAdd);

                ImGui.Unindent();
                ImGui.Dummy(new Vector2(0, 2f));
                ImGui.TextWrapped($"自动化");
                ImGui.Dummy(new Vector2(0, 2f));
                ImGui.Indent();

                changed |= ImGui.Checkbox("自动精制精炼度已满的装备", ref P.Config.DefaultListMateria);

                changed |= ImGui.Checkbox("自动修理装备", ref P.Config.DefaultListRepair);

                if (P.Config.DefaultListRepair)
                {
                    ImGui.TextWrapped($"修理阈值");
                    ImGui.SameLine();
                    ImGui.PushItemWidth(250);
                    changed |= ImGui.SliderInt("耐久度###SliderRepairDefault", ref P.Config.DefaultListRepairPercent, 0, 100, $"%d%%");
                }

                ImGui.PushItemWidth(250);
                if (ImGui.SliderFloat("列表两次制作之间的延迟（秒）", ref P.Config.ListCraftThrottle2, 0f, 2f, "%.1f"))
                {
                    if (P.Config.ListCraftThrottle2 < 0f)
                        P.Config.ListCraftThrottle2 = 0f;

                    if (P.Config.ListCraftThrottle2 > 2f)
                        P.Config.ListCraftThrottle2 = 2f;

                    P.Config.Save();
                }

                ImGui.Unindent();

                ImGui.Dummy(new Vector2(0, 5f));
                if (ImGui.CollapsingHeader("材料表设置"))
                {
                    ImGuiEx.TextWrapped(ImGuiColors.DalamudYellow, "查看过列表的材料表后，列设置才会生效。");

                    changed |= ImGui.Checkbox($"默认隐藏“背包”列", ref P.Config.DefaultHideInventoryColumn);
                    changed |= ImGui.Checkbox($"默认隐藏“雇员”列", ref P.Config.DefaultHideRetainerColumn);
                    changed |= ImGui.Checkbox($"默认隐藏“仍需数量”列", ref P.Config.DefaultHideRemainingColumn);
                    changed |= ImGui.Checkbox($"默认隐藏“来源”列", ref P.Config.DefaultHideCraftableColumn);
                    changed |= ImGui.Checkbox($"默认隐藏“可制作数量”列", ref P.Config.DefaultHideCraftableCountColumn);
                    changed |= ImGui.Checkbox($"默认隐藏“用于制作”列", ref P.Config.DefaultHideCraftItemsColumn);
                    changed |= ImGui.Checkbox($"默认隐藏“分类”列", ref P.Config.DefaultHideCategoryColumn);
                    changed |= ImGui.Checkbox($"默认隐藏“采集区域”列", ref P.Config.DefaultHideGatherLocationColumn);
                    changed |= ImGui.Checkbox($"默认隐藏“ID”列", ref P.Config.DefaultHideIdColumn);
                    changed |= ImGui.Checkbox($"默认启用“仅显示可制作 HQ 的配方”", ref P.Config.DefaultHQCrafts);
                    changed |= ImGui.Checkbox($"默认启用“颜色标记”", ref P.Config.DefaultColourValidation);

                    ImGui.Dummy(new Vector2(0, 5f));
                    changed |= ImGui.Checkbox($"从 Universalis 获取价格", ref P.Config.UseUniversalis);
                    if (P.Config.UseUniversalis)
                    {
                        changed |= ImGui.Checkbox($"仅在请求时获取价格", ref P.Config.UniversalisOnDemand);
                        ImGuiComponents.HelpMarker("启用后，需要逐个点击物品的按钮来获取价格。");
                    }
                }

                ImGui.Unindent();
                ImGui.Dummy(new Vector2(0, 10f));
            }

            if (changed)
            {
                P.Config.Save();
            }
        }

        private void ShowEnduranceMessage()
        {
            if (!P.Config.ViewedEnduranceMessage)
            {
                P.Config.ViewedEnduranceMessage = true;
                P.Config.Save();

                ImGui.OpenPopup("EndurancePopup");

                var windowSize = new Vector2(512 * ImGuiHelpers.GlobalScale,
                    ImGui.GetTextLineHeightWithSpacing() * 13 + 2 * ImGui.GetFrameHeightWithSpacing() * 2f);
                ImGui.SetNextWindowSize(windowSize);
                ImGui.SetNextWindowPos((ImGui.GetIO().DisplaySize - windowSize) / 2);

                using var popup = ImRaii.Popup("EndurancePopup",
                    ImGuiWindowFlags.AlwaysAutoResize | ImGuiWindowFlags.NoMove | ImGuiWindowFlags.NoResize | ImGuiWindowFlags.Modal);
                if (!popup)
                    return;

                ImGui.TextWrapped($@"最近有不少反馈称连续制作模式无法再自动设置材料数量。此前更新已将原有功能移至新的设置选项。");
                ImGui.Dummy(new Vector2(0));

                var imagePath = Path.Combine(Svc.PluginInterface.AssemblyLocation.DirectoryName!, "Images/EnduranceNewSetting.png");

                if (ThreadLoadImageHandler.TryGetTextureWrap(imagePath, out var img))
                {
                    ImGuiEx.LineCentered("###EnduranceNewSetting", () =>
                    {
                        ImGui.Image(img.Handle, new Vector2(img.Width, img.Height));
                    });
                }

                ImGui.Spacing();

                ImGui.TextWrapped($"此次调整恢复了连续制作模式最初的行为。如果不需要固定材料比例，请启用“最大数量模式”。");

                ImGui.SetCursorPosY(windowSize.Y - ImGui.GetFrameHeight() - ImGui.GetStyle().WindowPadding.Y);
                if (ImGui.Button("关闭", -Vector2.UnitX))
                {
                    ImGui.CloseCurrentPopup();
                }
            }
        }
    }

    public enum OpenWindow
    {
        None = 0,
        Main = 1,
        Endurance = 2,
        Macro = 3,
        Lists = 4,
        About = 5,
        Debug = 6,
        FCWorkshop = 7,
        SpecialList = 8,
        Overview = 9,
        Simulator = 10,
        RaphaelCache = 11,
        Assigner = 12,
        ExpertProfiles = 13,
    }
}
