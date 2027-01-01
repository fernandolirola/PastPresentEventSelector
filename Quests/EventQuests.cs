using PPES.Events;
using PPES.Factions;
using PPES.Services;
using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Spt.Config;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Utils;

namespace PPES.Quests;

/// <summary>
/// Adds the recreated event quests (built by tools/questgen) and the loot they need.
/// The quests are always in the table, so accepted ones survive the event ending; SPT hides them as event
/// quests and EventApplier, which runs right after, shows them while their event is picked.
/// </summary>
[Injectable(TypePriority = OnLoadOrder.PostLoad + 4999000)]
public sealed class EventQuests(
    TemplateTable templates,
    LocaleTable locales,
    HideoutTable hideout,
    BotTable botTable,
    GlobalTable globals,
    QuestConfig questConfig,
    InventoryConfig inventoryConfig,
    JsonUtil json,
    ISptLogger<EventQuests> logger) : IOnLoad
{
    private const string LockedCase = "6740987b89d5e1ddc603f4f0";
    private const string CaseKey = "67449b6c89d5e1ddc603f504";
    private const string Contraband = "67408903268737ef6908d432";
    private const string OpenedCase = "674078c4a9c9adf0450d59f9";
    // painted Atomic Defense CQCM masks the Casus belli quests ask for
    private static readonly string[] PaintedMasks = ["67a4b71ad3228756b6088ee2", "67a5c5b6dfdf568c9009af66", "67a5c5df782ce4655104db14", "67a5c5f37f52620c5b05b4d6",
        "67a5c6068fcd9fb73f0752cf", "67a5c61c7f52620c5b05b4d8", "67a5c657782ce4655104db16", "688b3bfa1ed594eccd0c45ee", "68a9a04373d52d47830759c7",
        "68a9a0b01696fb8c1e0ee9cc", "68a9a15d73d52d47830759c9"];
    private static readonly string[] QuestTextKeys = ["name", "description", "successMessageText", "failMessageText", "startedMessageText",
        "acceptPlayerMessage", "declinePlayerMessage", "completePlayerMessage", "changeQuestMessageText", "note"];

    public Task OnLoadAsync(CancellationToken cancellationToken)
    {
        try
        {
            var quests = json.Deserialize<Dictionary<MongoId, Quest>>(QuestCatalog.QuestsJson)!;
            var meta = QuestCatalog.Meta;
            var skipped = new HashSet<string>();
            var added = 0;
            questConfig.EventQuests ??= [];
            var seasonOf = EventCatalog.Seasonal
                .Where(s => s.RecreatedQuests is not null)
                .SelectMany(s => QuestCatalog.RecreatedFor(s.RecreatedQuests!).Select(id => (id, Season: Enum.Parse<SeasonalEventType>(s.Id, true))))
                .ToDictionary(x => x.id, x => x.Season);
            var left = new HashSet<string>();
            foreach (var id in quests.Keys.Select(k => k.ToString()))
                if (meta.Requires.TryGetValue(id, out var need) && !ModRequirements.Has(need))
                {
                    left.Add(id);
                    skipped.Add(need);
                }
            LeaveOutFollowUps(quests, left);
            foreach (var (id, quest) in quests)
            {
                if (left.Contains(id.ToString())) continue;
                templates.Quests[id] = quest;
                added++;
                var name = QuestCatalog.Locales["en"].GetValueOrDefault($"{id} name") ?? "";
                // same entry as SPT's own seasonal quests
                if (seasonOf.TryGetValue(id.ToString(), out var season))
                    questConfig.EventQuests[id] = new EventQuestData { Name = name, Season = season, StartTimestamp = 1341615600000, EndTimestamp = 0, Yearly = true };
                else
                    // an end date in the past hides the quest until its event is picked
                    questConfig.EventQuests[id] = new EventQuestData { Name = name, Season = SeasonalEventType.None, StartTimestamp = 0, EndTimestamp = 1, Yearly = false };
            }

            SwapRewards(meta.Swaps ?? []);
            AddLocales(QuestCatalog.Locales, meta.Aliases);
            LinkRecipes(quests.Where(q => !left.Contains(q.Key.ToString())));
            AddFactionLoot();
            if (inventoryConfig.RandomLootContainers.TryGetValue(OpenedCase, out var opened) && opened.RewardTplPool is { } pool)
                pool[Contraband] = pool.Values.DefaultIfEmpty(1).Sum();

            logger.Info($"{ConfigService.LogPrefix} Event quests ready ({added})" + (skipped.Count > 0 ? $", some skipped for missing {string.Join(", ", skipped)}" : ""));
        }
        catch (Exception ex)
        {
            logger.Error($"{ConfigService.LogPrefix} Event quests could not be added: {ex.Message}");
        }
        return Task.CompletedTask;
    }

    /// <summary>A follow-up of a quest that was left out could never start, so it is left out too.</summary>
    private static void LeaveOutFollowUps(Dictionary<MongoId, Quest> quests, HashSet<string> left)
    {
        bool grew;
        do
        {
            grew = false;
            foreach (var (id, quest) in quests)
            {
                if (left.Contains(id.ToString())) continue;
                var after = (quest.Conditions.AvailableForStart ?? [])
                    .Where(c => c.ConditionType == "Quest" && c.Target is not null)
                    .SelectMany(c => c.Target!.IsList ? c.Target.List! : [c.Target.Item!]);
                if (after.Any(left.Contains)) grew |= left.Add(id.ToString());
            }
        } while (grew);
    }

    private void AddLocales(Dictionary<string, Dictionary<string, string>> texts, Dictionary<string, string> aliases)
    {
        var english = texts["en"];
        foreach (var (language, lazy) in locales.Global)
        {
            var own = texts.GetValueOrDefault(language is "pt" ? "po" : language);
            lazy.AddTransformer(data =>
            {
                if (data is null) return data;
                // only missing keys, so quests that kept their texts in the game keep the translations
                foreach (var (key, value) in english)
                    data.TryAdd(key, own?.GetValueOrDefault(key) ?? value);
                // route copies of a quest show the texts of the quest they copy
                foreach (var (copy, source) in aliases)
                    foreach (var k in QuestTextKeys)
                        if (data.TryGetValue($"{source} {k}", out var text))
                            data[$"{copy} {k}"] = text;
                return data;
            });
        }
    }

    /// <summary>
    /// Rewards SPT lacks are given as stand-ins; when a mod that adds the real item is installed (WTT-ContentBackport),
    /// the stand-in is replaced: a weapon by its preset, anything else by the item, with an ammo box refilled with its own rounds.
    /// </summary>
    private void SwapRewards(List<QuestCatalog.Swap> swaps)
    {
        var items = templates.Items;
        foreach (var swap in swaps)
        {
            if (!items.ContainsKey(swap.To) || !templates.Quests.TryGetValue(swap.Quest, out var quest)) continue;
            foreach (var reward in quest.Rewards?.GetValueOrDefault("Success") ?? [])
            {
                if (reward.Items is not { Count: > 0 } list || list[0].Template != swap.From) continue;
                var preset = globals.ItemPresets?.Values.FirstOrDefault(p => p.Encyclopedia == swap.To);
                if (preset?.Items is { Count: > 0 } presetItems)
                {
                    var root = list[0].Id;
                    var ids = presetItems.ToDictionary(i => i.Id, i => i.Id == presetItems[0].Id ? root : new MongoId());
                    reward.Items = presetItems.Select(i => new Item
                    {
                        Id = ids[i.Id],
                        Template = i.Template,
                        ParentId = i.ParentId is { } parent && ids.TryGetValue(parent, out var p) ? p.ToString() : null,
                        SlotId = i.Id == presetItems[0].Id ? null : i.SlotId,
                        Upd = i.Id == presetItems[0].Id ? new Upd { StackObjectsCount = 1 } : null,
                    }).ToList();
                    continue;
                }
                list[0].Template = swap.To;
                var rounds = items[swap.To].Properties?.StackSlots?.FirstOrDefault()?.Properties?.Filters?.FirstOrDefault()?.Filter?.FirstOrDefault();
                foreach (var child in list.Where(i => i.SlotId == "cartridges"))
                    if (rounds is { } r) child.Template = r;
            }
        }
    }

    /// <summary>The game keeps the crafts of removed quests but not which quest opens them, so the quest's reward would match none.</summary>
    private void LinkRecipes(IEnumerable<KeyValuePair<MongoId, Quest>> quests)
    {
        var recipes = hideout.Production.Recipes ?? [];
        foreach (var (id, quest) in quests)
            foreach (var reward in quest.Rewards?.Values.SelectMany(r => r ?? []).Where(r => r.Type == RewardType.ProductionScheme) ?? [])
            {
                var product = reward.Items?.FirstOrDefault()?.Template;
                var recipe = recipes.FirstOrDefault(r => r.EndProduct == product && ((int)r.AreaType).ToString() == reward.TraderId?.ToString()
                    && r.Requirements?.Any(q => q.Type == "QuestComplete" && (q.QuestId is null || q.QuestId == id)) == true);
                if (recipe is null) continue;
                // SPT opens the craft to everyone while its quest is missing
                recipe.Locked = true;
                foreach (var requirement in recipe.Requirements!.Where(r => r.Type == "QuestComplete")) requirement.QuestId = id;
                // a quest that opens two crafts has them told apart by the station level
                if (recipe.Requirements!.FirstOrDefault(r => r.Type == "Area")?.RequiredLevel is { } level) reward.LoyaltyLevel = level;
            }
    }

    private void AddFactionLoot()
    {
        if (botTable.Types.TryGetValue(FactionCatalog.Smuggler.ToLowerInvariant(), out var smuggler) && smuggler?.BotInventory.Items?.Backpack is { } backpack)
        {
            // the Rogue loadout they are cloned from often has no backpack, and the cargo only goes there
            if (smuggler.BotChances?.EquipmentChances is { } chances) chances["Backpack"] = 100;
            // share of backpack picks, so a smuggler carries event cargo often but not always
            foreach (var (tpl, share) in new[] { (LockedCase, 0.3), (Contraband, 0.3), (CaseKey, 0.2) })
                LootShares.AddShare(backpack, tpl, share);
        }
        if (botTable.Types.TryGetValue(FactionCatalog.Pillager.ToLowerInvariant(), out var pillager) && pillager is not null
            && pillager.BotInventory.Equipment?.TryGetValue(EquipmentSlots.FaceCover, out var faces) == true && faces is not null)
        {
            if (pillager.BotChances?.EquipmentChances is { } chances) chances["FaceCover"] = Math.Max(chances.GetValueOrDefault("FaceCover"), 70);
            foreach (var mask in PaintedMasks)
                LootShares.AddShare(faces, mask, 0.4 / PaintedMasks.Length);
        }
    }
}
