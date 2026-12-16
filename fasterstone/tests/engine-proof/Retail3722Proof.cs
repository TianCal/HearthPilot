using SabberStoneCore.Model;
using SabberStoneCore.Tasks.PlayerTasks;
using static Core2026Proof;

internal static class Retail3722Proof
{
    internal static void Run()
    {
        CardFactsProof.RunWithoutClient();
        StandardSetsProof.Run(selectedProofs: new Action[] {
            B18TYoggCardsProof.Run, TimeAdmralHooktailProof.Run, EyemaulProof.Run,
            BashanaRunetotemProof.Run, B16AutoplayEmeraldProof.Run
        });
        B18TYoggProof.Pinned_YoggAutonomousTurnControl();
        ArcaneSeal();
        Console.WriteLine("PASS retail 37.2.2 engine proofs");
    }

    private static void ArcaneSeal()
    {
        foreach (bool initialCthun in new[] { false, true })
        {
            var game = CthunRulesProof.Fixture(initialCthun);
            var player = game.Player1;
            player.BaseMana = 5;
            var seal = Add(player, "BE_EVENT_106");
            Core2026Proof.Check(seal.Card.Implemented && seal.Cost == 5, "Arcane Seal is a playable 5-Cost spell");
            Core2026Proof.Check(game.Process(PlayCardTask.Any(player, seal)), "Arcane Seal play accepted");
            Core2026Proof.Check(player.BaseMana == 6 && player.RemainingMana == 0, "Arcane Seal grants an empty Mana Crystal");
            Core2026Proof.Check((player.Choice != null) == initialCthun, "Arcane Seal offers a choice only with C'Thun in the starting deck");
            if (initialCthun)
            {
                CthunRulesProof.Pick(game, "BE_013t4");
                Core2026Proof.Check(player.Choice == null && player.BoardZone.Count(m => m.Card.Id == "BE_013t5") == 2,
                    "Arcane Seal triggers the selected C'Thun ability");
            }
        }
        Console.WriteLine("PASS Arcane Seal BE_EVENT_106");
    }
}
