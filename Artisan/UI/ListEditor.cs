namespace Artisan.UI;

using Autocraft;
using CraftingLists;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Colors;
using Dalamud.Interface.Components;
using Dalamud.Interface.Windowing;
using ECommons;
using ECommons.DalamudServices;
using ECommons.ExcelServices;
using ECommons.ImGuiMethods;
using ECommons.Reflection;
using FFXIVClientStructs.FFXIV.Client.UI.Misc;
using global::Artisan.CraftingLogic;
using global::Artisan.CraftingLogic.Solvers;
using global::Artisan.GameInterop;
using global::Artisan.RawInformation.Character;
using global::Artisan.UI.Tables;
using IPC;
using Lumina.Excel.Sheets;
using Newtonsoft.Json;
using OtterGui;
using OtterGui.Filesystem;
using OtterGui.Raii;
using PunishLib.ImGuiMethods;
using RawInformation;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

internal class ListEditor : Window, IDisposable
{
    public bool Minimized = false;

    private Task? RegenerateTask = null;
    private CancellationTokenSource source = new CancellationTokenSource();
    private CancellationToken token;

    public bool Processing = false;

    internal List<uint> jobs = new();

    internal List<int> listMaterials = new();

    internal Dictionary<int, int> listMaterialsNew = new();

    internal string newListName = string.Empty;

    internal List<int> rawIngredientsList = new();

    internal Recipe? SelectedRecipe;

    internal Dictionary<uint, int> SelectedRecipeRawIngredients = new();

    internal Dictionary<uint, int> subtableList = new();

    private int timesToAdd = 1;

    public readonly RecipeSelector RecipeSelector;

    public readonly NewCraftingList SelectedList;

    private string newName = string.Empty;

    private bool RenameMode;

    internal string Search = string.Empty;

    public Dictionary<uint, int> SelectedListMateralsNew = new();

    public IngredientTable? Table;

    private bool ColourValidation = false;

    private bool HQSubcraftsOnly = false;

    private bool NeedsToRefreshTable = false;

    NewCraftingList? copyList;

    IngredientHelpers IngredientHelper = new();

    private bool hqSim = false;

    public bool loading;

    public ListEditor(NewCraftingList list)
        : base($"列表编辑器###{list.ID}")
    {
        SelectedList = list;
        RecipeSelector = new RecipeSelector(SelectedList);
        RecipeSelector.ItemAdded += RefreshTable;
        RecipeSelector.ItemDeleted += RefreshTable;
        RecipeSelector.ItemSkipTriggered += RefreshTable;
        IsOpen = true;
        P.ws.AddWindow(this);
        Size = new Vector2(1000, 600);
        SizeCondition = ImGuiCond.Appearing;
        ShowCloseButton = true;
        RespectCloseHotkey = false;
        NeedsToRefreshTable = true;

        if (P.Config.DefaultHQCrafts) HQSubcraftsOnly = true;
        if (P.Config.DefaultColourValidation) ColourValidation = true;
    }

    public void GenerateTable(CancellationTokenSource source)
    {
        Table?.Dispose();
        var list = IngredientHelper.GenerateList(SelectedList, source.Token);
        if (list is null || source.IsCancellationRequested)
        {
            Svc.Log.Debug($"Table list empty, aborting.");
            return;
        }
        Table = new IngredientTable(list);
    }

    public void RefreshTable(object? sender, bool e)
    {
        token = source.Token;
        Table = null;
        P.UniversalsisClient.PlayerWorld = Svc.ClientState.IsLoggedIn ? Svc.Objects.LocalPlayer?.CurrentWorld.RowId : 0;
        if (RegenerateTask == null || RegenerateTask.IsCompleted)
        {
            Svc.Log.Debug($"Starting regeneration");
            RegenerateTask = Task.Run(() => GenerateTable(source), token);
        }
        else
        {
            Svc.Log.Debug($"Stopping and restarting regeneration");
            if (source != null)
                source.Cancel();

            source = new();
            token = source.Token;
            RegenerateTask = Task.Run(() => GenerateTable(source), token);
        }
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

    private static bool GatherBuddy =>
        DalamudReflector.TryGetDalamudPlugin("GatherBuddy", out var gb, false, true);

    private static bool ItemVendor =>
        DalamudReflector.TryGetDalamudPlugin("Item Vendor Location", out var ivl, false, true);

    private static bool MonsterLookup =>
        DalamudReflector.TryGetDalamudPlugin("Monster Loot Hunter", out var mlh, false, true);

    private static unsafe void SearchItem(uint item) => ItemFinderModule.Instance()->SearchForItem(item);

    public class ListOrderCheck
    {
        public uint RecID;
        public int RecipeDepth = 0;
        public int RecipeDiff => Calculations.RecipeDifficulty(LuminaSheets.RecipeSheet[RecID]);
        public uint CraftType => LuminaSheets.RecipeSheet[RecID].CraftType.RowId;

        public int ListQuantity = 0;
        public ListItemOptions? ops;
    }

    public async override void Draw()
    {
        try
        {
            var btn = ImGuiHelpers.GetButtonSize("开始制作列表");

            if (Endurance.Enable || CraftingListUI.Processing)
                ImGui.BeginDisabled();

            if (ImGui.Button("开始制作列表"))
            {
                CraftingListUI.selectedList = this.SelectedList;
                CraftingListUI.StartList();
                this.IsOpen = false;
            }

            if (Endurance.Enable || CraftingListUI.Processing)
                ImGui.EndDisabled();

            ImGui.SameLine();
            var export = ImGuiHelpers.GetButtonSize("导出列表");

            if (ImGui.Button("导出列表"))
            {
                ImGui.SetClipboardText(JsonConvert.SerializeObject(this.SelectedList));
                Notify.Success("列表已导出到剪贴板。");
            }

            var restock = ImGuiHelpers.GetButtonSize("从雇员处补充材料");
            if (RetainerInfo.ATools)
            {
                ImGui.SameLine();

                if (Endurance.Enable || CraftingListUI.Processing)
                    ImGui.BeginDisabled();

                if (ImGui.Button($"从雇员处补充材料"))
                {
                    Task.Run(() => RetainerInfo.RestockFromRetainers(SelectedList));
                }

                ImGui.SameLine();
                if (ImGui.Checkbox("仅补充无法制作的材料", ref SelectedList.OnlyRestockNonCrafted))
                    P.Config.Save();

                if (Endurance.Enable || CraftingListUI.Processing)
                    ImGui.EndDisabled();
            }
            else
            {
                ImGui.SameLine();

                if (!RetainerInfo.AToolsInstalled)
                    ImGuiEx.Text(ImGuiColors.DalamudYellow, $"请安装 Allagan Tools 以使用雇员功能。");

                if (RetainerInfo.AToolsInstalled && !RetainerInfo.AToolsEnabled)
                    ImGuiEx.Text(ImGuiColors.DalamudYellow, $"请启用 Allagan Tools 以使用雇员功能。");

                if (RetainerInfo.AToolsEnabled)
                    ImGuiEx.Text(ImGuiColors.DalamudYellow, $"你已关闭 Allagan Tools 联动。");
            }

            if (ImGui.BeginTabBar("CraftingListEditor", ImGuiTabBarFlags.None))
            {
                if (ImGui.BeginTabItem("配方"))
                {
                    DrawRecipes();
                    ImGui.EndTabItem();
                }

                if (ImGui.BeginTabItem("材料"))
                {
                    if (NeedsToRefreshTable)
                    {
                        RefreshTable(null, true);
                        NeedsToRefreshTable = false;
                    }

                    DrawIngredients();
                    ImGui.EndTabItem();
                }

                if (ImGui.BeginTabItem("列表设置"))
                {
                    DrawListSettings();
                    ImGui.EndTabItem();
                }

                if (!SelectedList.IsPremade)
                {
                    if (ImGui.BeginTabItem("从其他列表复制"))
                    {
                        DrawCopyFromList();
                        ImGui.EndTabItem();
                    }
                }

                ImGui.EndTabBar();
            }
        }
        catch { }
    }


    private void DrawCopyFromList()
    {
        ImGuiEx.TextWrapped($"选择列表");
        if (ImGui.BeginTabBar($"##CopyListSelector"))
        {
            if (ImGui.BeginTabItem("用户列表##SelectorUserLists"))
            {
                ImGuiEx.SetNextItemFullWidth();
                if (ImGui.BeginCombo("###ListCopyComboUser", copyList is null ? "" : copyList.Name))
                {
                    if (ImGui.Selectable($""))
                    {
                        copyList = null;
                    }
                    foreach (var list in P.Config.NewCraftingLists.Where(x => x.ID != SelectedList.ID))
                    {
                        if (ImGui.Selectable($"{list.Name}###CopyListUser{list.ID}"))
                        {
                            copyList = list.JSONClone();
                        }
                    }

                    ImGui.EndCombo();
                }

                ImGui.EndTabItem();
            }
            if (ImGui.BeginTabItem("预设列表##SelectorPremadeLists"))
            {
                ImGuiEx.SetNextItemFullWidth();
                if (ImGui.BeginCombo("###ListCopyComboPremade", copyList is null ? "" : copyList.Name))
                {
                    if (ImGui.Selectable($""))
                    {
                        copyList = null;
                    }
                    foreach (var list in P.PremadeLists.PremadeCraftingLists.Where(x => x.ID != SelectedList.ID))
                    {
                        if (ImGui.Selectable($"{list.Name}###CopyListPremade{list.ID}"))
                        {
                            copyList = list.JSONClone();
                        }
                    }

                    ImGui.EndCombo();
                }
                ImGui.EndTabItem();
            }

            ImGui.EndTabBar();
        }
        

        if (copyList != null)
        {
            ImGui.Text($"将复制以下物品");
            ImGui.Indent();
            if (ImGui.BeginListBox("###ItemList", new(ImGui.GetContentRegionAvail().X, ImGui.GetContentRegionAvail().Y - 30f)))
            {
                foreach (var rec in copyList.Recipes.Distinct())
                {
                    ImGui.Text($"- {LuminaSheets.RecipeSheet[rec.ID].ItemResult.Value.Name.ToDalamudString()} x{rec.Quantity}");
                }

                ImGui.EndListBox();
            }
            ImGui.Unindent();
            if (ImGui.Button($"复制物品"))
            {
                foreach (var recipe in copyList.Recipes)
                {
                    if (SelectedList.Recipes.Any(x => x.ID == recipe.ID))
                    {
                        SelectedList.Recipes.First(x => x.ID == recipe.ID).Quantity += recipe.Quantity;
                    }
                    else
                        SelectedList.Recipes.Add(new ListItem() { Quantity = recipe.Quantity, ID = recipe.ID });
                }
                Notify.Success($"已将 {copyList.Name} 的全部物品复制到 {SelectedList.Name}。");
                RecipeSelector.Items = SelectedList.Recipes.Distinct().ToList();
                RefreshTable(null, true);
                P.Config.Save();
            }
        }
    }

    public void DrawRecipeSubTable()
    {
        int colCount = RetainerInfo.ATools ? 4 : 3;
        if (ImGui.BeginTable("###SubTableRecipeData", colCount, ImGuiTableFlags.Borders))
        {
            ImGui.TableSetupColumn("材料", ImGuiTableColumnFlags.WidthFixed);
            ImGui.TableSetupColumn("所需数量", ImGuiTableColumnFlags.WidthFixed);
            ImGui.TableSetupColumn("背包", ImGuiTableColumnFlags.WidthFixed);
            if (RetainerInfo.ATools)
                ImGui.TableSetupColumn("雇员", ImGuiTableColumnFlags.WidthFixed);
            ImGui.TableHeadersRow();

            if (subtableList.Count == 0)
                subtableList = SelectedRecipeRawIngredients;

            try
            {
                foreach (var item in subtableList)
                {
                    if (LuminaSheets.ItemSheet.ContainsKey(item.Key))
                    {
                        if (CraftingListHelpers.SelectedRecipesCraftable[item.Key]) continue;
                        ImGui.PushID($"###SubTableItem{item}");
                        var sheetItem = LuminaSheets.ItemSheet[item.Key];
                        var name = sheetItem.Name.ToString();
                        var count = item.Value;

                        ImGui.TableNextRow();
                        ImGui.TableNextColumn();
                        ImGui.Text($"{name}");
                        ImGui.TableNextColumn();
                        ImGui.Text($"{count}");
                        ImGui.TableNextColumn();
                        var invcount = CraftingListUI.NumberOfIngredient(item.Key);
                        if (invcount >= count)
                        {
                            var color = ImGuiColors.HealerGreen;
                            color.W -= 0.3f;
                            ImGui.TableSetBgColor(ImGuiTableBgTarget.RowBg1, ImGui.ColorConvertFloat4ToU32(color));
                        }

                        ImGui.Text($"{invcount}");

                        if (RetainerInfo.ATools && RetainerInfo.CacheBuilt)
                        {
                            ImGui.TableNextColumn();
                            int retainerCount = 0;
                            retainerCount = RetainerInfo.GetRetainerItemCount(sheetItem.RowId);

                            ImGuiEx.Text($"{retainerCount}");

                            if (invcount + retainerCount >= count)
                            {
                                var color = ImGuiColors.HealerGreen;
                                color.W -= 0.3f;
                                ImGui.TableSetBgColor(ImGuiTableBgTarget.RowBg1, ImGui.ColorConvertFloat4ToU32(color));
                            }

                        }

                        ImGui.PopID();

                    }
                }
            }
            catch (Exception ex)
            {
                Svc.Log.Error(ex, "SubTableRender");
            }

            ImGui.EndTable();
        }
    }
    public void DrawRecipeData()
    {
        var showOnlyCraftable = P.Config.ShowOnlyCraftable;

        if (ImGui.Checkbox("###ShowCraftableCheckbox", ref showOnlyCraftable))
        {
            P.Config.ShowOnlyCraftable = showOnlyCraftable;
            P.Config.Save();

            if (showOnlyCraftable)
            {
                RetainerInfo.TM.Abort();
                RetainerInfo.TM.Enqueue(async () => await RetainerInfo.LoadCache());
            }
        }

        ImGui.SameLine();
        ImGui.TextWrapped("仅显示材料充足的配方（重新切换以刷新）");

        if (P.Config.ShowOnlyCraftable && RetainerInfo.ATools)
        {
            var showOnlyCraftableRetainers = P.Config.ShowOnlyCraftableRetainers;
            if (ImGui.Checkbox("###ShowCraftableRetainersCheckbox", ref showOnlyCraftableRetainers))
            {
                P.Config.ShowOnlyCraftableRetainers = showOnlyCraftableRetainers;
                P.Config.Save();

                CraftingListUI.CraftableItems.Clear();
                RetainerInfo.TM.Abort();
                RetainerInfo.TM.Enqueue(async () => await RetainerInfo.LoadCache());
            }

            ImGui.SameLine();
            ImGui.TextWrapped("计入雇员库存");
        }

        var preview = SelectedRecipe is null
                          ? string.Empty
                          : $"{SelectedRecipe!.Value.ItemResult.Value.Name.ToDalamudString().ToString()} ({LuminaSheets.ClassJobSheet[SelectedRecipe!.Value.CraftType.RowId + 8].Abbreviation.ToString()})";

        if (ImGui.BeginCombo("选择配方", preview))
        {
            DrawRecipeList();

            ImGui.EndCombo();
        }

        if (SelectedRecipe! != null)
        {
            if (ImGui.CollapsingHeader("配方信息")) DrawRecipeOptions();
            if (SelectedRecipeRawIngredients.Count == 0)
                CraftingListHelpers.AddRecipeIngredientsToList(SelectedRecipe!, ref SelectedRecipeRawIngredients);

            if (ImGui.CollapsingHeader("基础材料"))
            {
                ImGui.Text("所需基础材料");
                DrawRecipeSubTable();
            }

            ImGui.Spacing();
            ImGui.PushItemWidth(ImGui.GetContentRegionAvail().Length() / 2f);
            ImGui.TextWrapped("添加次数");
            ImGui.SameLine();
            ImGui.InputInt("###TimesToAdd", ref timesToAdd, 1, 5);
            ImGui.PushItemWidth(-1f);

            if (timesToAdd < 1)
                ImGui.BeginDisabled();

            if (ImGui.Button("添加到列表", new Vector2(ImGui.GetContentRegionAvail().X / 2, 30)))
            {
                AddToList(SelectedRecipe!.Value, false, true);
            }

            ImGui.SameLine();
            if (ImGui.Button("添加到列表（含所有中间素材）", new Vector2(ImGui.GetContentRegionAvail().X, 30)))
            {
                AddToList(SelectedRecipe!.Value, true, true);
            }

            if (timesToAdd < 1)
                ImGui.EndDisabled();


        }
        if (ImGui.Checkbox("数量变更后调整所有中间素材", ref SelectedList.TidyAfter))
            P.Config.Save();

        ImGuiComponents.HelpMarker("启用后，将按需求调整列表中的数量，补齐缺少的制作项，并重新排序，确保移除物品后仍能按正确顺序制作。\n\n" +
            "当前选中物品会被视为最终成品，只调整其所需的中间素材。例如修改木材数量时，使用该木材的其他成品数量不会随之调整。");
        ImGui.Separator();

        if (ImGui.Button($"排序"))
        {
            SelectedList.SortList();
            RecipeSelector.Items = SelectedList.Recipes.Distinct().ToList();
        }
        if (ImGui.IsItemHovered())
        {
            ImGuiEx.Tooltip($"按配方依赖深度和难度对列表排序。依赖深度取决于所需材料对列表中其他配方的依赖层数。\n\n" +
                $"例如 {LuminaSheets.RecipeSheet[35508].ItemResult.Value.Name.ToDalamudString()} 需要 {LuminaSheets.ItemSheet[36186].Name}，后者又需要 {LuminaSheets.ItemSheet[36189].Name}。三者都在列表中时，前者的依赖深度为 3。\n" +
                $"不依赖其他配方的物品深度为 1，会排到列表顶部，例如 {LuminaSheets.RecipeSheet[5299].ItemResult.Value.Name.ToDalamudString()}。\n\n" +
                $"同一深度内再按游戏中的配方难度排序，使相似配方尽量排在一起。");
        }

        ImGui.SameLine();
        if (ImGui.Button($"切换启用状态"))
        {
            ToggleList();
        }
        if (ImGui.IsItemHovered())
        {
            ImGuiEx.Tooltip("切换列表中所有物品的跳过或启用状态。");
        }

        Task.Run(() =>
        {
            listTime = CraftingListUI.GetListTimer(SelectedList);
        });
        string duration = listTime == TimeSpan.Zero ? "未知" : string.Format("{0:D2}天 {1:D2}小时 {2:D2}分 {3:D2}秒", listTime.Days, listTime.Hours, listTime.Minutes, listTime.Seconds);
        ImGui.SameLine();
        ImGui.Text($"预计列表用时 {duration}");

        if (loading)
        {
            ImGui.SameLine();
            ImGuiEx.LineCentered(() => ImGuiEx.TextUnderlined(GradientColor.Get(ImGuiColors.DalamudWhite, ImGuiColors.DalamudYellow, 200), "正在刷新列表数量"));
        }

    }

    private void AddToList(Recipe r, bool withSubcrafts, bool regenerate = false)
    {
        SelectedListMateralsNew.Clear();
        listMaterialsNew.Clear();

        if (withSubcrafts)
            CraftingListUI.AddAllSubcrafts(r, SelectedList, 1, timesToAdd);

        Svc.Log.Debug($"正在添加 {r.ItemResult.Value.Name.ToDalamudString().ToString()}，共 {timesToAdd} 次");
        if (SelectedList.Recipes.Any(x => x.ID == r.RowId))
        {
            SelectedList.Recipes.First(x => x.ID == r.RowId).Quantity += timesToAdd;
        }
        else
        {
            SelectedList.Recipes.Add(new ListItem() { ID = r.RowId, Quantity = timesToAdd });
        }

        if (SelectedList.TidyAfter && regenerate)
            CraftingListHelpers.TidyUpList(SelectedList);

        if (SelectedList.Recipes.First(x => x.ID == r.RowId).ListItemOptions is null)
        {
            SelectedList.Recipes.First(x => x.ID == r.RowId).ListItemOptions = new ListItemOptions { NQOnly = SelectedList.AddAsQuickSynth };
        }
        else
        {
            SelectedList.Recipes.First(x => x.ID == r.RowId).ListItemOptions.NQOnly = SelectedList.AddAsQuickSynth;
        }

        RecipeSelector.Items = SelectedList.Recipes.Distinct().ToList();

        if (regenerate)
        {
            RefreshTable(null, true);

            P.Config.Save();
            if (P.Config.ResetTimesToAdd)
                timesToAdd = 1;
        }
    }

    //private void SortList()
    //{
    //    List<ListItem> newList = new();
    //    List<ListOrderCheck> order = new();
    //    foreach (var item in SelectedList.Recipes.Distinct())
    //    {
    //        var orderCheck = new ListOrderCheck();
    //        var r = LuminaSheets.RecipeSheet[item.ID];
    //        orderCheck.RecID = r.RowId;
    //        int maxDepth = 0;
    //        foreach (var ing in r.Ingredients().Where(x => x.Amount > 0).Select(x => x.Item.RowId))
    //        {
    //            CheckIngredientRecipe(ing, orderCheck);
    //            if (orderCheck.RecipeDepth > maxDepth)
    //            {
    //                maxDepth = orderCheck.RecipeDepth;
    //            }
    //            orderCheck.RecipeDepth = 0;
    //        }
    //        orderCheck.RecipeDepth = maxDepth;
    //        orderCheck.ListQuantity = item.Quantity;
    //        orderCheck.ops = item.ListItemOptions ?? new ListItemOptions();
    //        order.Add(orderCheck);
    //    }

    //    foreach (var ord in order.OrderBy(x => x.RecipeDepth).ThenBy(x => x.RecipeDiff).ThenBy(x => x.CraftType))
    //    {
    //        newList.Add(new ListItem() { ID = ord.RecID, Quantity = ord.ListQuantity, ListItemOptions = ord.ops });
    //    }

    //    SelectedList.Recipes = newList;
    //    P.Config.Save();
    //}

    bool toggleLast;

    private void ToggleList()
    {
        toggleLast = !toggleLast;
        foreach (var result in SelectedList.Recipes)
        {
            result.ListItemOptions.Skipping = toggleLast;
        }
    }

    TimeSpan listTime;

    //private void CheckIngredientRecipe(uint ing, ListOrderCheck orderCheck)
    //{
    //    foreach (var result in SelectedList.Recipes.Distinct().Select(x => LuminaSheets.RecipeSheet[x.ID]))
    //    {
    //        if (result.ItemResult.RowId == ing)
    //        {
    //            orderCheck.RecipeDepth += 1;
    //            foreach (var subIng in result.Ingredients().Where(x => x.Amount > 0).Select(x => x.Item.RowId))
    //            {
    //                CheckIngredientRecipe(subIng, orderCheck);
    //            }
    //            return;
    //        }
    //    }
    //}

    private Dictionary<uint, string> RecipeLabels = new Dictionary<uint, string>();
    private void DrawRecipeList()
    {
        if (P.Config.ShowOnlyCraftable && !RetainerInfo.CacheBuilt)
        {
            if (RetainerInfo.ATools)
                ImGui.TextWrapped($"正在建立雇员缓存 {(RetainerInfo.RetainerData.Values.Any() ? RetainerInfo.RetainerData.FirstOrDefault().Value.Count : "0")}/{LuminaSheets.RecipeSheet!.Select(x => x.Value).SelectMany(x => x.Ingredients()).Where(x => x.Item.RowId != 0 && x.Amount > 0).DistinctBy(x => x.Item.RowId).Count()}");
            ImGui.TextWrapped($"正在建立可制作物品列表 {CraftingListUI.CraftableItems.Count}/{LuminaSheets.RecipeSheet.Count}");
            ImGui.Spacing();
        }

        ImGui.Text("搜索");
        ImGui.SameLine();
        ImGui.InputText("###RecipeSearch", ref Search, 150);
        if (ImGui.Selectable(string.Empty, SelectedRecipe == null))
        {
            SelectedRecipe = null;
        }

        IEnumerable<Recipe> recipes = P.Config.ShowOnlyCraftable && RetainerInfo.CacheBuilt
    ? CraftingListUI.CraftableItems
        .Where(x => x.Value)
        .Select(x => x.Key)
    : LuminaSheets.RecipeSheet.Values;

        recipes = recipes.Where(x => IsValidRecipe(x));

        if (Search.Length > 0 && ImGui.Selectable("添加全部可见物品"))
        {
            Task.Run(() =>
            {
                foreach (var r in recipes)
                {
                    AddToList(r, false);
                }
            }).ContinueWith(_ => { RefreshTable(null, true); P.Config.Save(); });
        }

        if (Search.Length > 0 && ImGui.Selectable("添加全部可见物品（含中间素材）"))
        {
            Task.Run(() =>
            {
                foreach (var r in recipes)
                {
                    AddToList(r, true);
                }
            }).ContinueWith(_ => { RefreshTable(null, true); P.Config.Save(); });
        }

        ImGui.Separator();

        foreach (var recipe in recipes)
        {
            try
            {
                DrawRecipe(recipe);
            }
            catch (Exception ex)
            {
                Svc.Log.Error(ex, "DrawRecipeList");
            }
        }

        bool IsValidRecipe(Recipe recipe)
        {
            if (recipe.Number == 0) return false;
            if (recipe.ItemResult.RowId == 0) return false;

            if (!string.IsNullOrEmpty(Search))
            {
                return Regex.IsMatch(
                    recipe.ItemResult.Value.Name.GetText(true),
                    Search,
                    RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
            }

            return true;
        }

        void DrawRecipe(Recipe recipe)
        {
            ImGui.PushID((int)recipe.RowId);

            if (!RecipeLabels.TryGetValue(recipe.RowId, out var label))
            {
                label =
                    $"{recipe.ItemResult.Value.Name.ToDalamudString()} " +
                    $"({LuminaSheets.ClassJobSheet[recipe.CraftType.RowId + 8].Abbreviation} " +
                    $"{recipe.RecipeLevelTable.Value.ClassJobLevel})";

                RecipeLabels[recipe.RowId] = label;
            }

            if (ImGui.Selectable(label, recipe.RowId == SelectedRecipe?.RowId))
            {
                subtableList.Clear();
                SelectedRecipeRawIngredients.Clear();
                SelectedRecipe = recipe;
            }

            ImGui.PopID();
        }

    }


    private void DrawRecipeOptions()
    {
        {
            List<uint> craftingJobs = LuminaSheets.RecipeSheet.Values.Where(x => x.ItemResult.Value.Name.ToDalamudString().ToString() == SelectedRecipe!.Value.ItemResult.Value.Name.ToDalamudString().ToString()).Select(x => x.CraftType.Value.RowId + 8).ToList();
            string[]? jobstrings = LuminaSheets.ClassJobSheet.Values.Where(x => craftingJobs.Any(y => y == x.RowId)).Select(x => x.Abbreviation.ToString()).ToArray();
            ImGui.Text($"制作职业 {string.Join(", ", jobstrings)}");
        }

        var ItemsRequired = SelectedRecipe!.Value.Ingredients();

        int numRows = RetainerInfo.ATools ? 6 : 5;
        if (ImGui.BeginTable("###RecipeTable", numRows, ImGuiTableFlags.Borders))
        {
            ImGui.TableSetupColumn("材料", ImGuiTableColumnFlags.WidthFixed);
            ImGui.TableSetupColumn("所需数量", ImGuiTableColumnFlags.WidthFixed);
            ImGui.TableSetupColumn("背包", ImGuiTableColumnFlags.WidthFixed);
            if (RetainerInfo.ATools)
                ImGui.TableSetupColumn("雇员", ImGuiTableColumnFlags.WidthFixed);
            ImGui.TableSetupColumn("获取方式", ImGuiTableColumnFlags.WidthFixed);
            ImGui.TableSetupColumn("来源", ImGuiTableColumnFlags.WidthFixed);
            ImGui.TableHeadersRow();
            try
            {
                foreach (var value in ItemsRequired.Where(x => x.Amount > 0))
                {
                    jobs.Clear();
                    string ingredient = LuminaSheets.ItemSheet[value.Item.RowId].Name.ToString();
                    Recipe? ingredientRecipe = CraftingListHelpers.GetIngredientRecipe(value.Item.RowId);
                    ImGui.TableNextRow();
                    ImGui.TableNextColumn();
                    ImGuiEx.Text($"{ingredient}");
                    ImGui.TableNextColumn();
                    ImGuiEx.Text($"{value.Amount}");
                    ImGui.TableNextColumn();
                    var invCount = CraftingListUI.NumberOfIngredient(value.Item.RowId);
                    ImGuiEx.Text($"{invCount}");

                    if (invCount >= value.Amount)
                    {
                        var color = ImGuiColors.HealerGreen;
                        color.W -= 0.3f;
                        ImGui.TableSetBgColor(ImGuiTableBgTarget.RowBg1, ImGui.ColorConvertFloat4ToU32(color));
                    }

                    ImGui.TableNextColumn();
                    if (RetainerInfo.ATools && RetainerInfo.CacheBuilt)
                    {
                        int retainerCount = 0;
                        retainerCount = RetainerInfo.GetRetainerItemCount(value.Item.RowId);

                        ImGuiEx.Text($"{retainerCount}");

                        if (invCount + retainerCount >= value.Amount)
                        {
                            var color = ImGuiColors.HealerGreen;
                            color.W -= 0.3f;
                            ImGui.TableSetBgColor(ImGuiTableBgTarget.RowBg1, ImGui.ColorConvertFloat4ToU32(color));
                        }

                        ImGui.TableNextColumn();
                    }

                    if (ingredientRecipe is not null)
                    {
                        if (ImGui.Button($"制作###search{ingredientRecipe.Value.RowId}"))
                        {
                            SelectedRecipe = ingredientRecipe;
                        }
                    }
                    else
                    {
                        ImGui.Text("采集");
                    }

                    ImGui.TableNextColumn();
                    if (ingredientRecipe is not null)
                    {
                        try
                        {
                            jobs.AddRange(LuminaSheets.RecipeSheet.Values.Where(x => x.ItemResult.RowId == ingredientRecipe.Value.ItemResult.RowId).Select(x => x.CraftType.RowId + 8));
                            string[]? jobstrings = LuminaSheets.ClassJobSheet.Values.Where(x => jobs.Any(y => y == x.RowId)).Select(x => x.Abbreviation.ToString()).ToArray();
                            ImGui.Text(string.Join(", ", jobstrings));
                        }
                        catch (Exception ex)
                        {
                            Svc.Log.Error(ex, "JobStrings");
                        }

                    }
                    else
                    {
                        try
                        {
                            var gatheringItem = LuminaSheets.GatheringItemSheet?.Where(x => x.Value.Item.RowId == value.Item.RowId).FirstOrDefault().Value;
                            if (gatheringItem != null)
                            {
                                var jobs = LuminaSheets.GatheringPointBaseSheet?.Values.Where(x => x.Item.Any(y => y.RowId == gatheringItem.Value.RowId)).Select(x => x.GatheringType).ToList();
                                List<string> tempArray = new();
                                if (jobs!.Any(x => x.Value.RowId is 0 or 1)) tempArray.Add(LuminaSheets.ClassJobSheet[16].Abbreviation.ToString());
                                if (jobs!.Any(x => x.Value.RowId is 2 or 3)) tempArray.Add(LuminaSheets.ClassJobSheet[17].Abbreviation.ToString());
                                if (jobs!.Any(x => x.Value.RowId is 4 or 5)) tempArray.Add(LuminaSheets.ClassJobSheet[18].Abbreviation.ToString());
                                ImGui.Text($"{string.Join(", ", tempArray)}");
                                continue;
                            }

                            var spearfish = LuminaSheets.SpearfishingItemSheet?.Where(x => x.Value.Item.Value.RowId == value.Item.RowId).FirstOrDefault().Value;
                            if (spearfish != null && spearfish.Value.Item.Value.Name.ToString() == ingredient)
                            {
                                ImGui.Text($"{LuminaSheets.ClassJobSheet[18].Abbreviation.ToString()}");
                                continue;
                            }

                            var fishSpot = LuminaSheets.FishParameterSheet?.Where(x => x.Value.Item.RowId == value.Item.RowId).FirstOrDefault().Value;
                            if (fishSpot != null)
                            {
                                ImGui.Text($"{LuminaSheets.ClassJobSheet[18].Abbreviation.ToString()}");
                            }


                        }
                        catch (Exception ex)
                        {
                            Svc.Log.Error(ex, "JobStrings");
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Svc.Log.Error(ex, "RecipeIngreds");
            }

            ImGui.EndTable();
        }

    }

    public override void OnClose()
    {
        Table?.Dispose();
        source.Cancel();
        P.ws.RemoveWindow(this);
    }

    private void DrawIngredients()
    {
        if (SelectedList.ID != 0)
        {
            if (SelectedList.Recipes.Count > 0)
            {
                DrawTotalIngredientsTable();
            }
            else
            {
                ImGui.Text($"请先向列表添加物品，以显示材料页面。");
            }
        }
    }
    private void DrawTotalIngredientsTable()
    {
        if (Table == null && RegenerateTask.IsCompleted)
        {
            if (ImGui.Button($"创建材料表失败，请重试。"))
            {
                RefreshTable(null, true);
            }
            return;
        }
        if (Table == null)
        {
            ImGui.TextUnformatted($"正在填充材料表，请稍候。");
            var a = IngredientHelper.CurrentIngredient;
            var b = IngredientHelper.MaxIngredient;
            var progress = b == 0 ? 0 : (float)a / b;
            ImGui.ProgressBar(progress, new(ImGui.GetContentRegionAvail().X, default), $"{progress * 100:f2}%");
            return;
        }
        var legendRows = ColourValidation ? (RetainerInfo.ATools ? 3 : 2) : 0;
        var legendRowHeight = Math.Max(23f, ImGui.GetTextLineHeight()) + ImGui.GetStyle().ItemSpacing.Y;
        var footerHeight = ImGui.GetFrameHeightWithSpacing() + legendRows * legendRowHeight;
        ImGui.BeginChild("###IngredientsListTable", new Vector2(ImGui.GetContentRegionAvail().X, ImGui.GetContentRegionAvail().Y - footerHeight));
        Table._nameColumn.ShowColour = ColourValidation;
        Table._inventoryColumn.HQOnlyCrafts = HQSubcraftsOnly;
        Table._retainerColumn.HQOnlyCrafts = HQSubcraftsOnly;
        Table._nameColumn.ShowHQOnly = HQSubcraftsOnly;
        var frameTimer = System.Diagnostics.Stopwatch.StartNew();
        Table.UpdateSubcraftCounts();
        Table.Draw(ImGui.GetTextLineHeight() + 2 * ImGui.GetStyle().CellPadding.Y);
        if (frameTimer.ElapsedMilliseconds > 50)
            Svc.Log.Debug($"[IngredientTable] Slow frame: {frameTimer.ElapsedMilliseconds} ms for {Table.ListItems.Count} items");
        ImGui.EndChild();

        ImGui.Checkbox($"仅显示可制作 HQ 的配方", ref HQSubcraftsOnly);

        ImGuiComponents.HelpMarker($"对于可制作的材料，仅统计背包{(RetainerInfo.ATools ? "和雇员" : "")}中的 HQ 数量。");

        ImGui.SameLine();
        ImGui.Checkbox("启用颜色标记", ref ColourValidation);

        ImGui.SameLine();

        if (ImGui.GetIO().KeyShift)
        {
            if (ImGui.Button($"将全部所需材料导出为纯文本"))
            {
                StringBuilder sb = new();
                foreach (var item in Table.ListItems.Where(x => x.Required > 0))
                {
                    sb.AppendLine($"{item.Required}x {item.Data.Name}");
                }

                if (!string.IsNullOrEmpty(sb.ToString()))
                {
                    ImGui.SetClipboardText(sb.ToString());
                    Notify.Success($"所需材料已复制到剪贴板。");
                }
                else
                {
                    Notify.Error($"没有需要复制的材料。");
                }
            }
        }
        else
        {
            if (ImGui.Button($"将仍需材料导出为纯文本"))
            {
                StringBuilder sb = new();
                foreach (var item in Table.ListItems.Where(x => x.Remaining > 0))
                {
                    sb.AppendLine($"{item.Remaining}x {item.Data.Name}");
                }

                if (!string.IsNullOrEmpty(sb.ToString()))
                {
                    ImGui.SetClipboardText(sb.ToString());
                    Notify.Success($"仍需材料已复制到剪贴板。");
                }
                else
                {
                    Notify.Error($"没有仍需补充的材料。");
                }
            }

            if (ImGui.IsItemHovered())
            {
                ImGuiEx.Tooltip($"按住 Shift 可切换为导出全部所需材料。");
            }

        }

        if (GatherChill.IsEnabled())
        {
            ImGui.SameLine();
            if (ImGui.Button("将仍需材料发送到 Gather & Chill"))
            {
                var items = Table.ListItems
                    .Where(x => x.Remaining > 0 && !x.Sources.Contains(1) && !Feesh.IsFish(x.Data.RowId) && GatherChill.CanGather(x.Data.RowId))
                    .Select(x => (x.Data.RowId, x.Remaining))
                    .ToArray();

                if (items.Length > 0)
                {
                    var added = GatherChill.OverwriteGatherList(items);
                    Notify.Success($"已向 Gather & Chill 发送 {added} 种物品。");
                    if (added > 0)
                        GatherChill.OpenWindow();
                }
                else
                {
                    Notify.Error($"剩余材料中没有 Gather & Chill 可采集的物品。");
                }
            }

            if (ImGui.IsItemHovered())
            {
                ImGuiEx.Tooltip($"用所有仍需的可采集材料替换 Gather & Chill 的采集列表。");
            }
        }

        if (Feesh.IsEnabled())
        {
            ImGui.SameLine();
            if (ImGui.Button("将仍需鱼类发送到 Feesh"))
            {
                var items = Table.ListItems
                    .Where(x => x.Remaining > 0 && !x.Sources.Contains(1) && Feesh.CanFish(x.Data.RowId))
                    .Select(x => (x.Data.RowId, x.Remaining))
                    .ToArray();

                if (items.Length == 0)
                    Notify.Error($"剩余材料中没有 Feesh 可钓的鱼类。");
                else if (Feesh.CatchList(items))
                    Notify.Success($"Feesh 正在钓取 {items.Length} 种鱼类。");
                else
                    Notify.Error($"Feesh 无法开始钓鱼，原因请查看其日志。");
            }

            if (ImGui.IsItemHovered())
            {
                ImGuiEx.Tooltip($"让 Feesh 钓取所有仍需的鱼类。在列表完成或删除前，这些鱼会受到保护，避免被 Feesh 的背包清理功能处理。");
            }
        }

        ImGui.SameLine();
        if (ImGui.Button("需要帮助？"))
            ImGui.OpenPopup("HelpPopup");

        if (ColourValidation)
        {
            ImGui.PushStyleColor(ImGuiCol.Button, ImGuiColors.HealerGreen);
            ImGui.BeginDisabled(true);
            ImGui.Button("", new Vector2(23, 23));
            ImGui.EndDisabled();
            ImGui.PopStyleColor();
            ImGui.SameLine();
            ImGui.SetCursorPosX(ImGui.GetCursorPosX() - 7);
            ImGui.Text($" - 背包中已有全部所需物品{(SelectedList.SkipIfEnough && SelectedList.SkipLiteral ? "" : "，或已有使用该材料制成的物品，因此无需补充")}");

            if (RetainerInfo.ATools)
            {
                ImGui.PushStyleColor(ImGuiCol.Button, ImGuiColors.DalamudOrange);
                ImGui.BeginDisabled(true);
                ImGui.Button("", new Vector2(23, 23));
                ImGui.EndDisabled();
                ImGui.PopStyleColor();
                ImGui.SameLine();
                ImGui.SetCursorPosX(ImGui.GetCursorPosX() - 7);
                ImGui.Text($" - 背包和雇员合计已有全部所需物品");
            }

            ImGui.PushStyleColor(ImGuiCol.Button, ImGuiColors.ParsedBlue);
            ImGui.BeginDisabled(true);
            ImGui.Button("", new Vector2(23, 23));
            ImGui.EndDisabled();
            ImGui.PopStyleColor();
            ImGui.SameLine();
            ImGui.SetCursorPosX(ImGui.GetCursorPosX() - 7);
            ImGui.Text($" - 背包库存加上可制作数量已满足需求。");
        }


        var windowSize = new Vector2(1024 * ImGuiHelpers.GlobalScale,
            ImGui.GetTextLineHeightWithSpacing() * 13 + 2 * ImGui.GetFrameHeightWithSpacing());
        ImGui.SetNextWindowSize(windowSize);
        ImGui.SetNextWindowPos((ImGui.GetIO().DisplaySize - windowSize) / 2);

        using var popup = ImRaii.Popup("HelpPopup",
            ImGuiWindowFlags.AlwaysAutoResize | ImGuiWindowFlags.NoMove | ImGuiWindowFlags.NoResize | ImGuiWindowFlags.Modal);
        if (!popup)
            return;

        ImGui.TextWrapped($"材料表显示制作列表所需的全部材料，包括背包数量、材料来源以及可采集区域等信息。");
        ImGui.Dummy(new Vector2(0));
        ImGui.BulletText($"点击列标题，可通过输入文字或预设条件筛选结果。");
        ImGui.BulletText($"右键点击列标题，可显示、隐藏列或调整列宽。");
        ImGui.BulletText($"右键点击材料名称，可打开更多操作菜单。");
        ImGui.BulletText($"拖动列标题之间高亮的区域，可调整列顺序。");
        ImGui.BulletText($"如果看不到物品，请检查是否有红色列标题，它表示该列已启用筛选。右键点击标题可清除筛选。");
        ImGui.BulletText($"安装以下插件可扩展材料表功能。\n- Allagan Tools（启用全部雇员功能）\n- Item Vendor Lookup\n- Gatherbuddy\n- Gather & Chill（采集物品或添加到采集列表）\n- WahTools（通过 Feesh 钓鱼）\n- Monster Loot Hunter");
        ImGui.BulletText($"采集时可按“仍需数量”和“来源”筛选缺少的物品，再按采集区域排序，以减少移动时间。");

        ImGui.SetCursorPosY(windowSize.Y - ImGui.GetFrameHeight() - ImGui.GetStyle().WindowPadding.Y);
        if (ImGui.Button("关闭帮助", -Vector2.UnitX))
            ImGui.CloseCurrentPopup();
    }

    private void DrawListSettings()
    {
        ImGui.BeginChild("ListSettings", ImGui.GetContentRegionAvail(), false);
        var skipIfEnough = SelectedList.SkipIfEnough;
        if (ImGui.Checkbox("跳过无需制作的材料", ref skipIfEnough))
        {
            SelectedList.SkipIfEnough = skipIfEnough;
            P.Config.Save();
        }
        ImGuiComponents.HelpMarker($"跳过列表中无需继续制作的材料。");

        if (skipIfEnough)
        {
            ImGui.Indent();
            if (ImGui.Checkbox("仅按列表目标数量判断是否跳过", ref SelectedList.SkipLiteral))
            {
                P.Config.Save();
            }

            ImGuiComponents.HelpMarker("当背包数量不足时，继续制作到列表从零开始制作所能得到的总数量。\n\n" +
                "判断方式为 [单次产出数量] × [制作次数] 与 [背包数量] 比较。\n\n" +
                "适合为列表之外的项目准备材料，例如部队工房工程。\n\n" +
                "材料表的“仍需数量”和颜色标记也会按此方式计算，不再考虑该材料可用于制作的成品库存。");
            ImGui.Unindent();
        }

        if (!CharacterInfo.MateriaExtractionUnlocked())
            ImGui.BeginDisabled();

        var materia = SelectedList.Materia;
        if (ImGui.Checkbox("自动精制魔晶石", ref materia))
        {
            SelectedList.Materia = materia;
            P.Config.Save();
        }

        if (!CharacterInfo.MateriaExtractionUnlocked())
        {
            ImGui.EndDisabled();

            ImGuiComponents.HelpMarker("当前角色尚未解锁魔晶石精制，将忽略此设置。");
        }
        else
            ImGuiComponents.HelpMarker("穿戴装备的精炼度达到 100% 时，自动精制魔晶石。");

        var repair = SelectedList.Repair;
        if (ImGui.Checkbox("自动修理", ref repair))
        {
            SelectedList.Repair = repair;
            P.Config.Save();
        }

        ImGuiComponents.HelpMarker($"任意装备耐久达到所设阈值时自动修理。\n\n当前最低装备耐久为 {RepairManager.GetMinEquippedPercent()}%，NPC 修理费用为 {RepairManager.GetNPCRepairPrice()} 金币。\n\n无法使用暗物质自行修理时，会尝试寻找附近的修理 NPC。");

        if (SelectedList.Repair)
        {
            ImGui.PushItemWidth(200);
            if (ImGui.SliderInt("##repairp", ref SelectedList.RepairPercent, 10, 100, "%d%%"))
                P.Config.Save();
        }

        if (ImGui.Checkbox("新添加的物品默认使用简易制作", ref SelectedList.AddAsQuickSynth))
            P.Config.Save();

        ImGui.EndChild();
    }

    private void DrawRecipes()
    {
        if (!SelectedList.IsPremade)
            DrawRecipeData();

        ImGui.Spacing();
        RecipeSelector.Draw(RecipeSelector.maxSize + 16f + ImGui.GetStyle().ScrollbarSize);
        ImGui.SameLine();

        if (RecipeSelector.Current?.ID > 0)
            ItemDetailsWindow.Draw("配方选项", DrawRecipeSettingsHeader, DrawRecipeSettings);
    }

    private void DrawRecipeSettings()
    {
        var selectedListItem = RecipeSelector.Items[RecipeSelector.CurrentIdx].ID;
        var recipe = LuminaSheets.RecipeSheet[RecipeSelector.Current.ID];
        var count = RecipeSelector.Items[RecipeSelector.CurrentIdx].Quantity;

        ImGuiEx.LineCentered(() => ImGuiEx.TextUnderlined($"{recipe.ItemResult.Value.Name}"));

        var disabled = SelectedList.IsPremade;

        if (disabled)
            ImGui.BeginDisabled();
        ImGui.TextWrapped("调整数量");
        ImGuiEx.SetNextItemFullWidth(-30);
        ImGui.InputInt("###AdjustQuantity", ref count);
        if (ImGui.IsItemDeactivatedAfterEdit())
        {
            if (count >= 0)
            {
                Task.Run(() =>
                {
                    loading = true;
                    SelectedList.Recipes.First(x => x.ID == selectedListItem).Quantity = count;

                    if (SelectedList.TidyAfter)
                    {
                        CraftingListUI.AddAllSubcrafts(recipe, SelectedList, 1, count);
                        RecipeSelector.Items = SelectedList.Recipes.Distinct().ToList();

                        CraftingListHelpers.TidyUpList(SelectedList);

                        SelectedList.SortList();
                        RecipeSelector.Items = SelectedList.Recipes.Distinct().ToList();
                        var newIdx = RecipeSelector.Items.IndexOf(x => x.ID == selectedListItem);
                        RecipeSelector.SetCurrent(newIdx);
                    }

                    P.Config.Save();
                    loading = false;
                });
            }
            NeedsToRefreshTable = true;
        }

        if (disabled)
            ImGui.EndDisabled();

        if (SelectedList.Recipes.First(x => x.ID == selectedListItem).ListItemOptions is null)
        {
            SelectedList.Recipes.First(x => x.ID == selectedListItem).ListItemOptions = new();
        }

        var options = SelectedList.Recipes.First(x => x.ID == selectedListItem).ListItemOptions;

        if (recipe.CanQuickSynth)
        {
            var NQOnly = options.NQOnly;
            if (ImGui.Checkbox("对此物品使用简易制作", ref NQOnly))
            {
                options.NQOnly = NQOnly;
                P.Config.Save();
            }

            ImGui.SameLine();
            if (ImGui.Button("应用到全部###QuickSynthAll"))
            {
                foreach (var r in SelectedList.Recipes.Where(n => LuminaSheets.RecipeSheet[n.ID].CanQuickSynth))
                {
                    if (r.ListItemOptions == null)
                    { r.ListItemOptions = new(); }
                    r.ListItemOptions.NQOnly = options.NQOnly;
                }
                Notify.Success($"已将简易制作设置应用到列表全部物品。");
                P.Config.Save();
            }

            if (NQOnly && !P.Config.UseConsumablesQuickSynth)
            {
                if (ImGui.Checkbox("尚未启用简易制作时使用消耗品。是否启用？", ref P.Config.UseConsumablesQuickSynth))
                    P.Config.Save();
            }
        }
        else
        {
            ImGui.TextWrapped("此物品无法简易制作。");
        }

        if (disabled)
            ImGui.BeginDisabled();
        var matchingRecipes = LuminaSheets.recipeLookup[selectedListItem.NameOfRecipe()].ToList();

        if (matchingRecipes.Count > 1)
        {
            var pre = $"{LuminaSheets.ClassJobSheet[recipe.CraftType.RowId + 8].Abbreviation.ToString()}";
            ImGui.TextWrapped("切换制作职业");
            ImGuiEx.SetNextItemFullWidth(-30);
            if (ImGui.BeginCombo("###SwitchJobCombo", pre))
            {
                foreach (var altJob in matchingRecipes)
                {
                    var altJ = $"{LuminaSheets.ClassJobSheet[altJob.CraftType.RowId + 8].Abbreviation.ToString()}";
                    if (ImGui.Selectable($"{altJ}"))
                    {
                        try
                        {
                            if (SelectedList.Recipes.Any(x => x.ID == altJob.RowId))
                            {
                                SelectedList.Recipes.First(x => x.ID == altJob.RowId).Quantity += SelectedList.Recipes.First(x => x.ID == selectedListItem).Quantity;
                                SelectedList.Recipes.Remove(SelectedList.Recipes.First(x => x.ID == selectedListItem));
                                RecipeSelector.Items.RemoveAt(RecipeSelector.CurrentIdx);
                                RecipeSelector.Current = RecipeSelector.Items.First(x => x.ID == altJob.RowId);
                                RecipeSelector.CurrentIdx = RecipeSelector.Items.IndexOf(RecipeSelector.Current);
                            }
                            else
                            {
                                SelectedList.Recipes.First(x => x.ID == selectedListItem).ID = altJob.RowId;
                                RecipeSelector.Items[RecipeSelector.CurrentIdx].ID = altJob.RowId;
                                RecipeSelector.Current = RecipeSelector.Items[RecipeSelector.CurrentIdx];
                            }
                            NeedsToRefreshTable = true;

                            P.Config.Save();
                        }
                        catch
                        {

                        }
                    }
                }

                ImGui.EndCombo();
            }
        }

        if (disabled)
            ImGui.EndDisabled();

        var config = P.Config.RecipeConfigs.GetValueOrDefault(selectedListItem) ?? new();
        {
            if (config.DrawFood(true))
            {
                P.Config.RecipeConfigs[selectedListItem] = config;
                P.Config.Save();
            }

            ImGui.SameLine();

            if (ImGui.Button($"应用到全部###FoodApplyAll"))
            {
                foreach (var r in SelectedList.Recipes.Distinct())
                {
                    var o = P.Config.RecipeConfigs.GetValueOrDefault(r.ID) ?? new();
                    o.requiredFood = config.requiredFood;
                    o.requiredFoodHQ = config.requiredFoodHQ;
                    P.Config.RecipeConfigs[r.ID] = o;
                }
                P.Config.Save();
            }
        }
        {
            if (config.DrawPotion(true))
            {
                Svc.Log.Debug($"Updated pot for {selectedListItem}");
                P.Config.RecipeConfigs[selectedListItem] = config;
                P.Config.Save();
            }

            ImGui.SameLine();

            if (ImGui.Button($"应用到全部###PotionApplyAll"))
            {
                foreach (var r in SelectedList.Recipes.Distinct())
                {
                    var o = P.Config.RecipeConfigs.GetValueOrDefault(r.ID) ?? new();
                    o.requiredPotion = config.requiredPotion;
                    o.requiredPotionHQ = config.requiredPotionHQ;
                    P.Config.RecipeConfigs[r.ID] = o;
                }
                P.Config.Save();
            }
        }

        {
            if (config.DrawManual(true))
            {
                P.Config.RecipeConfigs[selectedListItem] = config;
                P.Config.Save();
            }

            ImGui.SameLine();

            if (ImGui.Button($"应用到全部###ManualApplyAll"))
            {
                foreach (var r in SelectedList.Recipes.Distinct())
                {
                    var o = P.Config.RecipeConfigs.GetValueOrDefault(r.ID) ?? new();
                    o.requiredManual = config.requiredManual;
                    P.Config.RecipeConfigs[r.ID] = o;
                }
                P.Config.Save();
            }
        }

        {
            if (config.DrawSquadronManual(true))
            {
                P.Config.RecipeConfigs[selectedListItem] = config;
                P.Config.Save();
            }

            ImGui.SameLine();

            if (ImGui.Button($"应用到全部###SquadManualApplyAll"))
            {
                foreach (var r in SelectedList.Recipes.Distinct())
                {
                    var o = P.Config.RecipeConfigs.GetValueOrDefault(r.ID) ?? new();
                    o.requiredSquadronManual = config.requiredSquadronManual;
                    P.Config.RecipeConfigs[r.ID] = o;
                }
                P.Config.Save();
            }
        }

        var stats = CharacterStats.GetBaseStatsForClassHeuristic((Job)((uint)Job.CRP + recipe.CraftType.RowId));
        stats.AddConsumables(new(config.RequiredFood, config.RequiredFoodHQ), new(config.RequiredPotion, config.RequiredPotionHQ), CharacterInfo.FCCraftsmanshipbuff);
        var craft = Crafting.BuildCraftStateForRecipe(stats, (Job)((uint)Job.CRP + recipe.CraftType.RowId), recipe);
        craft.InitialQuality = Simulator.GetStartingQuality(recipe, hqSim, craft.StatLevel);
        if (config.DrawSolver(craft, true, false))
        {
            P.Config.RecipeConfigs[selectedListItem] = config;
            P.Config.Save();
        }

        ImGui.SameLine();

        if (ImGui.Button($"应用到全部###SolverOnAll"))
        {
            foreach (var r in SelectedList.Recipes.Distinct())
            {
                var o = P.Config.RecipeConfigs.GetValueOrDefault(r.ID) ?? new();
                o.SolverType = config.SolverType;
                o.SolverFlavour = config.SolverFlavour;
                P.Config.RecipeConfigs[r.ID] = o;
            }
            P.Config.Save();
        }

        if (P.Config.ExpertSolverConfig.EnableExpertProfiles)
        {
            if (config.DrawExpertProfiles(craft, true))
            {
                P.Config.RecipeConfigs[selectedListItem] = config;
                P.Config.Save();
            }

            if (config.CurrentSolverType.Contains("Expert") || config.CurrentSolverType == "" && craft.CraftExpert)
            {
                ImGui.SameLine();
                if (ImGui.Button($"应用到全部###ExpertProfileOnAll"))
                {
                    foreach (var r in SelectedList.Recipes.Distinct())
                    {
                        var o = P.Config.RecipeConfigs.GetValueOrDefault(r.ID) ?? new();
                        o.expertProfileID = config.expertProfileID;
                        P.Config.RecipeConfigs[r.ID] = o;
                    }
                    P.Config.Save();
                }
            }
        }

        config.DrawWarnings(craft);

        RaphaelCache.DrawRaphaelDropdown(craft, false);

        ImGuiEx.TextV("制作要求");
        ImGui.SameLine();
        using var style = ImRaii.PushStyle(ImGuiStyleVar.ItemSpacing, new Vector2(0, ImGui.GetStyle().ItemSpacing.Y));
        ImGui.SameLine(137.6f.Scale());
        ImGui.TextWrapped($"难度 {craft.CraftProgress} | 耐久 {craft.CraftDurability} | 品质 {(craft.CraftCollectible ? craft.CraftQualityMin3 : craft.CraftQualityMax)}");
        ImGuiComponents.HelpMarker($"显示完成制作所需的进展、配方耐久和目标品质。收藏品会显示达到最高档位所需的品质，可据此选择合适的宏。");

        ImGui.Checkbox($"假设初始品质已达上限（用于模拟）", ref hqSim);

        var solverHint = Simulator.SimulatorResult(recipe, config, craft, out var hintColor, hqSim);
        if (!recipe.IsExpert)
            ImGuiEx.TextWrapped(hintColor, solverHint);
        else
            ImGuiEx.TextWrapped($"请先在模拟器中运行此配方以获取结果。");
    }

    private void DrawRecipeSettingsHeader()
    {
        if (!RenameMode)
        {
            if (IconButtons.IconTextButton(FontAwesomeIcon.Pen, $"{SelectedList.Name.Replace($"%", "%%")}"))
            {
                newName = SelectedList.Name;
                RenameMode = true;
            }
        }
        else
        {
            if (ImGui.InputText("###RenameMode", ref newName, 200, ImGuiInputTextFlags.EnterReturnsTrue))
            {
                if (newName.Length > 0)
                {
                    SelectedList.Name = newName;
                    P.Config.Save();
                }
                RenameMode = false;
            }
        }
    }

    public void Dispose()
    {
        source.Cancel();
        RecipeSelector.ItemAdded -= RefreshTable;
        RecipeSelector.ItemDeleted -= RefreshTable;
        RecipeSelector.ItemSkipTriggered -= RefreshTable;
    }
}

internal class RecipeSelector : ItemSelector<ListItem>
{
    public float maxSize = 100;

    private readonly NewCraftingList List;

    public RecipeSelector(NewCraftingList list)
        : base(list.Recipes.Distinct().ToList(),
            Flags.Add | Flags.Delete | Flags.Move)
    {
        List = list;
        if (list.IsPremade)
            this.ListFlags = Flags.Move;
    }

    protected override bool Filtered(int idx)
    {
        return false;
    }

    protected override bool OnAdd(string name)
    {
        if (name.Trim().All(char.IsDigit))
        {
            var id = Convert.ToUInt32(name);
            if (LuminaSheets.RecipeSheet.Values.Any(x => x.ItemResult.RowId == id))
            {
                var recipe = LuminaSheets.RecipeSheet.Values.First(x => x.ItemResult.RowId == id);
                if (recipe.Number == 0) return false;
                if (List.Recipes.Any(x => x.ID == recipe.RowId))
                {
                    List.Recipes.First(x => x.ID == recipe.RowId).Quantity += 1;
                }
                else
                {
                    List.Recipes.Add(new ListItem() { ID = recipe.RowId, Quantity = 1 });
                }

                if (!Items.Any(x => x.ID == recipe.RowId)) Items.Add(List.Recipes.First(x => x.ID == recipe.RowId));
            }
        }
        else
        {
            if (LuminaSheets.RecipeSheet.Values.TryGetFirst(
                    x => x.ItemResult.Value.Name.ToDalamudString().ToString().Equals(name, StringComparison.CurrentCultureIgnoreCase),
                    out var recipe))
            {
                if (recipe.Number == 0) return false;
                if (List.Recipes.Any(x => x.ID == recipe.RowId))
                {
                    List.Recipes.First(x => x.ID == recipe.RowId).Quantity += 1;
                }
                else
                {
                    List.Recipes.Add(new ListItem() { ID = recipe.RowId, Quantity = 1 });
                }

                if (!Items.Any(x => x.ID == recipe.RowId)) Items.Add(List.Recipes.First(x => x.ID == recipe.RowId));
            }
        }

        P.Config.Save();

        return true;
    }

    protected override bool OnDelete(int idx)
    {
        var ItemId = Items[idx];
        List.Recipes.Remove(ItemId);
        Items.RemoveAt(idx);
        P.Config.Save();
        return true;
    }

    protected override bool OnDraw(int idx, out bool changes)
    {
        changes = false;
        var ItemId = Items[idx];
        var itemCount = ItemId.Quantity;
        var yield = LuminaSheets.RecipeSheet[ItemId.ID].AmountResult * itemCount;
        var label =
            $"{idx + 1}. {ItemId.ID.NameOfRecipe()} x{itemCount}{(yield != itemCount ? $"（总计 {yield} 个）" : string.Empty)}";
        maxSize = ImGui.CalcTextSize(label).X > maxSize ? ImGui.CalcTextSize(label).X : maxSize;

        if (ItemId.ListItemOptions is null)
        {
            ItemId.ListItemOptions = new();
            P.Config.Save();
        }

        using (var col = ImRaii.PushColor(ImGuiCol.Text, itemCount == 0 || ItemId.ListItemOptions.Skipping ? ImGuiColors.DalamudRed : ImGuiColors.DalamudWhite))
        {
            var res = ImGui.Selectable(label, idx == CurrentIdx);
            ImGuiEx.Tooltip($"右键点击可{(ItemId.ListItemOptions.Skipping ? "启用" : "跳过")}此配方。");
            if (ImGui.IsItemClicked(ImGuiMouseButton.Right))
            {
                ItemId.ListItemOptions.Skipping = !ItemId.ListItemOptions.Skipping;
                changes = true;
                P.Config.Save();
            }
            return res;
        }
    }

    protected override bool OnMove(int idx1, int idx2)
    {
        List.Recipes.Move(idx1, idx2);
        Items.Move(idx1, idx2);
        if (!List.IsPremade)
            P.Config.Save();
        return true;
    }
}

internal class ListFolders : ItemSelector<NewCraftingList>
{
    protected bool Premade;
    public ListFolders(List<NewCraftingList> source, bool premade = false)
        : base(source, Flags.Add | Flags.Delete | Flags.Move | Flags.Filter | Flags.Duplicate)
    {
        CurrentIdx = -1;
        Premade = premade;
        if (premade)
            ListFlags = Flags.Filter;
    }

    protected override string DeleteButtonTooltip()
    {
        return "永久删除此制作列表。\r\n按住 Ctrl 并点击确认。\r\n此操作无法撤销。";
    }

    protected override bool Filtered(int idx)
    {
        return Filter.Length != 0 && !Items[idx].Name.Contains(
                   Filter,
                   StringComparison.InvariantCultureIgnoreCase);
    }

    protected override bool OnAdd(string name)
    {
        var list = new NewCraftingList { Name = name };
        list.SetID();
        list.Save(true);

        return true;
    }

    protected override bool OnDelete(int idx)
    {
        if (Premade) return false;

        if (P.ws.Windows.TryGetFirst(
                x => x.WindowName.Contains(CraftingListUI.selectedList.ID.ToString()) && x.GetType() == typeof(ListEditor),
                out var window))
        {
            P.ws.RemoveWindow(window);
        }

        P.Config.NewCraftingLists.RemoveAt(idx);
        P.Config.Save();

        Feesh.ReleaseAll();

        if (!CraftingListUI.Processing)
            CraftingListUI.selectedList = new NewCraftingList();
        return true;
    }

    protected override bool OnDraw(int idx, out bool changes)
    {
        changes = false;
        var l = Premade ? P.PremadeLists.PremadeCraftingLists[idx] : P.Config.NewCraftingLists[idx];
        var disabled = (CraftingListUI.Processing && CraftingListUI.selectedList.ID == l.ID) || l.Locked;
        if (disabled)
            ImGui.BeginDisabled();

        using var id = ImRaii.PushId(idx);
        var selected = ImGui.Selectable($"{l.Name} (ID: {l.ID})", idx == CurrentIdx);
        if (selected)
        {
            if (!P.ws.Windows.Any(x => x.WindowName.Contains(l.ID.ToString())))
            {
                Interface.SetupValues();
                ListEditor editor = new(l);
            }
            else
            {
                P.ws.Windows.TryGetFirst(
                    x => x.WindowName.Contains(l.ID.ToString()),
                    out var window);
                window.BringToFront();
            }

            if (!CraftingListUI.Processing)
                CraftingListUI.selectedList = l;
        }

        if (!CraftingListUI.Processing)
        {
            if (ImGui.IsItemClicked(ImGuiMouseButton.Right))
            {
                if (CurrentIdx == idx)
                {
                    CurrentIdx = -1;
                    CraftingListUI.selectedList = new NewCraftingList();
                }
                else
                {
                    CurrentIdx = idx;
                    CraftingListUI.selectedList = l;
                }
            }
        }

        if (disabled)
            ImGui.EndDisabled();

        return selected;
    }

    protected override bool OnDuplicate(string name, int idx)
    {
        var baseList = P.Config.NewCraftingLists[idx];
        NewCraftingList newList = new NewCraftingList();
        newList = baseList.JSONClone();
        newList.Name = name;
        newList.SetID();
        newList.Save();
        return true;
    }

    protected override bool OnMove(int idx1, int idx2)
    {
        P.Config.NewCraftingLists.Move(idx1, idx2);
        return true;
    }
}