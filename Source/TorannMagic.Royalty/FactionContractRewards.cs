using RimWorld;
using RimWorld.QuestGen;
using Verse;

namespace TorannMagic.Royalty;

internal static class FactionContractRewards
{
    internal static void Add(Faction sponsor, Map home, string success, int favor, int goodwill, params ThingDefCount[] supplies)
        => AddAlternatives(sponsor, home, success, favor, goodwill, supplies);

    internal static void AddAlternatives(Faction sponsor, Map home, string success, int favor, int goodwill, params ThingDefCount[][] bundles)
    {
        var quest = QuestGen.quest;
        var selection = new QuestPart_Choice();

        AddChoice(new Reward_RoyalFavor { faction = sponsor, amount = favor }, new QuestPart_GiveRoyalFavor
        {
            faction = sponsor, amount = favor, inSignal = success, giveToAccepter = true
        });

        foreach (var bundle in bundles)
        {
            var items = new Reward_Items();
            foreach (var entry in bundle)
            {
                var def = entry.ThingDef;
                var item = ThingMaker.MakeThing(def, def.MadeFromStuff ? GenStuff.DefaultStuffFor(def) : null);
                item.stackCount = entry.Count;
                items.items.Add(item);
            }
            AddChoice(items, new QuestPart_DropPods
            {
                inSignal = success, mapParent = home.Parent, Things = items.items, useTradeDropSpot = true,
                sendStandardLetter = true
            });
        }

        if (goodwill > 0 && sponsor.PlayerGoodwill < 100 && sponsor.def.CanEverBeNonHostile)
        {
            int increase = System.Math.Min(goodwill, 100 - sponsor.PlayerGoodwill);
            AddChoice(new Reward_Goodwill { faction = sponsor, amount = increase }, new QuestPart_FactionGoodwillChange
            {
                faction = sponsor, change = increase, inSignal = success
            });
        }
        quest.AddPart(selection);

        void AddChoice(Reward reward, QuestPart payment)
        {
            var choice = new QuestPart_Choice.Choice();
            choice.rewards.Add(reward);
            choice.questParts.Add(payment);
            selection.choices.Add(choice);
            quest.AddPart(payment);
        }
    }
}
