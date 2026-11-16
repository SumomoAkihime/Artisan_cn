using Artisan.CraftingLists;
using Artisan.GameInterop;
using Artisan.RawInformation;
using Dalamud.Interface.Windowing;
using ECommons.ImGuiMethods;
using Dalamud.Bindings.ImGui;
using System;

namespace Artisan.UI
{
    internal class ProcessingWindow : Window
    {
        public ProcessingWindow() : base("列表制作进度###ProcessingList", ImGuiWindowFlags.AlwaysAutoResize | ImGuiWindowFlags.NoCollapse)
        {
            IsOpen = true;
            ShowCloseButton = false;
            RespectCloseHotkey = false;
            SizeCondition = ImGuiCond.Appearing;
        }

        public override bool DrawConditions()
        {
            if (CraftingListUI.Processing)
                return true;

            return false;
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

        public unsafe override void Draw()
        {
            try
            {
                if (CraftingListUI.Processing)
                {
                    CraftingListFunctions.ProcessList(CraftingListUI.selectedList);

                    //if (ImGuiEx.AddHeaderIcon("OpenConfig", FontAwesomeIcon.Cog, new ImGuiEx.HeaderIconOptions() { Tooltip = "Open Config" }))
                    //{
                    //    P.PluginUi.IsOpen = true;
                    //}

                    ImGui.Text($"正在处理 {CraftingListUI.selectedList.Name}");
                    ImGui.Separator();
                    ImGui.Spacing();
                    if (CraftingListUI.CurrentProcessedItem != 0)
                    {
                        ImGuiEx.TextV($"正在制作 {LuminaSheets.RecipeSheet[CraftingListUI.CurrentProcessedItem].ItemResult.Value.Name.ToDalamudString().ToString()}");
                        ImGuiEx.TextV($"当前物品进度 {CraftingListUI.CurrentProcessedItemCount} / {CraftingListUI.CurrentProcessedItemListCount}");
                        ImGuiEx.TextV($"列表总进度 {CraftingListFunctions.CurrentIndex + 1} / {CraftingListUI.selectedList.ExpandedList.Count}");

                        string duration = CraftingListFunctions.ListEndTime == TimeSpan.Zero ? "未知" : string.Format("{0:D2}天 {1:D2}小时 {2:D2}分 {3:D2}秒", CraftingListFunctions.ListEndTime.Days, CraftingListFunctions.ListEndTime.Hours, CraftingListFunctions.ListEndTime.Minutes, CraftingListFunctions.ListEndTime.Seconds);
                        ImGuiEx.TextV($"预计剩余时间 {duration}");

                    }

                    if (!CraftingListFunctions.Paused)
                    {
                        if (ImGui.Button("暂停"))
                        {
                            CraftingListFunctions.Paused = true;
                            P.TM.Abort();
                            CraftingListFunctions.CLTM.Abort();
                            PreCrafting.Tasks.Clear();
                        }
                    }
                    else
                    {
                        if (ImGui.Button("继续"))
                        {
                            if (Crafting.CurState is Crafting.State.IdleNormal or Crafting.State.IdleBetween)
                            {
                                var recipe = LuminaSheets.RecipeSheet[CraftingListUI.CurrentProcessedItem];
                                PreCrafting.Tasks.Add((() => PreCrafting.TaskSelectRecipe(recipe), default));
                            }

                            CraftingListFunctions.Paused = false;
                        }
                    }

                    ImGui.SameLine();
                    if (ImGui.Button("取消"))
                    {
                        CraftingListUI.Processing = false;
                        CraftingListFunctions.Paused = false;
                        P.TM.Abort();
                        CraftingListFunctions.CLTM.Abort();
                        PreCrafting.Tasks.Clear();
                        Crafting.CraftFinished -= CraftingListUI.UpdateListTimer;
                    }
                }
            }
            catch { }
        }
    }
}
