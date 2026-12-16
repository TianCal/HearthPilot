using System.Runtime.CompilerServices;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enchants;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static partial class TurnValueExperiment
{
    // Exercise retail card rules in the offline simulator.
    private static void VerifyRetail372(ExperimentMeta meta)
    {
        const string treasureFiend = "BE_EVENT_103", firstCorrupted = "BE_EVENT_104",
            fallenHorusath = "BE_EVENT_105", arcaneSeal = "BE_EVENT_106",
            remnant = "BE_EVENT_107", whispers = "BE_EVENT_108";
        const string titanBane = "BE_784", improvisor = "JAIL_321",
            aqir = "BE_721", brute = "BE_085t", yeti = "CS2_182", crocolisk = "CS2_120";
        const string fanatic = "BE_013t5", summonAbility = "BE_013t4";

        foreach (var (cardId, dbfId) in new[]
        {
            (treasureFiend, 129818), (firstCorrupted, 132666), (fallenHorusath, 132665),
            (arcaneSeal, 132663), (remnant, 132533), (whispers, 132536)
        })
        {
            var card = Cards.FromId(cardId);
            Assert(card.AssetId == dbfId && card.Implemented && meta.IsStandard(card) &&
                meta.Manifest.Standard.Any(member => member.DbfId == dbfId), $"{cardId} is missing from black-empire Standard");
        }

        Assert(Cards.FromId(titanBane).Cost == 9, "Y'Shaarj should cost 9");
        Assert(Cards.FromId(improvisor).Health == 3, "Tricksy Improviser should have 3 Health");
        Assert(Cards.FromId(brute).Cost == 3, "C'thrax Brute should cost 3");
        var goliath = Build(Request("ROGUE", [Hand(aqir)], [yeti, crocolisk, yeti]));
        Play(goliath, goliath.Player1.HandZone.Single().Id);
        Assert(goliath.Player1.HandZone.Count == 2 && goliath.Player1.DeckZone.Count == 1,
            "Aqir Goliath did not draw exactly two cards");
        Console.WriteLine("advisor-live-smoke: 37.2.0 balance changes passed");

        Assert(Cards.FromId("BE_009").Cost == 10, "Mastermind Yogg-Saron should cost 10");
        Assert(Cards.FromId("TIME_713").Cost == 6, "Time Adm'ral Hooktail should cost 6");
        Assert(Cards.FromId("BE_349t") is { Cost: 2, ATK: 2, Health: 1, Rush: true },
            "Tremoring Elemental should be a 2-Cost 2/1 with Rush");
        Assert(Cards.FromId("BE_349").Text.Contains("2/1 Elementals", StringComparison.Ordinal),
            "Eyemaul text should describe 2/1 Elementals");
        Console.WriteLine("advisor-live-smoke: 37.2.2 balance changes passed");

        VerifyTreasureFiend();
        VerifyArcaneSeal();
        VerifyRemnant();
        VerifyWhispers();
        VerifyLivePlayerEnchantments();
        VerifyFirstCorrupted();
        VerifyFallenHorusath();
        VerifyWickerfangLegCopy();
        Console.WriteLine("advisor-live-smoke: six 37.2.0 Standard events passed");
        VerifyStoredTreantAndOldGodAlias();
        VerifyCthunDruid();
        VerifyDormantLiveSync();
        VerifyUnknownDeadMinions();
        VerifyUnknownHandMinionFallback();
        VerifyFelwoodTreantLiveProgress();
        VerifyCthunLiveProgress();
        VerifyCthunLiveAbilityChoice();
        VerifyAmirdrassilLiveUses();
        VerifyEliseLiveCompositeLocation();
        VerifyHandManaLiveProgress();
        VerifyGlobalLiveProgress();
        VerifyTargetChoiceSimulation();

        void VerifyAmirdrassilLiveUses()
        {
            foreach (var (damage, scriptData1, nextUse) in new[] { (1, 2, 2), (2, 3, 3), (1, 3, 3), (2, 0, 3) })
            {
                var request = Request("DRUID", [], [yeti, crocolisk, yeti, crocolisk]);
                request.OwnHero.UsedMana = 5;
                request.OwnBoard = [new LiveBoardEntityDto
                {
                    EntityId = 202, CardId = "FIR_907", IsLocation = true,
                    Health = 3, Damage = damage, ScriptData1 = scriptData1
                }];
                var game = Build(request);
                var owner = game.Player1;
                var location = owner.BoardZone.GetLocations().Single();
                int expectedScriptData = scriptData1 != 0 ? scriptData1 : location.Card[GameTag.TAG_SCRIPT_DATA_NUM_1];
                int restoredScriptData = location[GameTag.TAG_SCRIPT_DATA_NUM_1];
                Assert(location.Location.UsesCompleted == nextUse - 1 && restoredScriptData == expectedScriptData,
                    $"Amirdrassil use {nextUse} restored {location.Location.UsesCompleted} completed uses and script data {restoredScriptData} (expected {expectedScriptData})");
                int mana = owner.RemainingMana, armor = owner.Hero.Armor;
                Assert(LocationRules.Activate(owner, location), $"Amirdrassil use {nextUse} was not legal");
                Assert(owner.RemainingMana == mana + nextUse && owner.HandZone.Count == nextUse &&
                    owner.Hero.Armor == armor + nextUse,
                    $"Amirdrassil use {nextUse} should refresh {nextUse} mana, draw {nextUse} cards and gain {nextUse} armor");
            }
            Console.WriteLine("advisor-live-smoke: Amirdrassil live uses passed");
        }

        void VerifyEliseLiveCompositeLocation()
        {
            const string body = "TLC_100t2";
            const int first = 117843, second = 117785;
            var hand = Hand(body);
            hand.ModularPart1 = first;
            hand.ModularPart2 = second;
            var location = new LiveBoardEntityDto
            {
                EntityId = 201, CardId = body, IsLocation = true, Health = Cards.FromId(body).Health,
                ModularPart1 = first, ModularPart2 = second
            };
            var friendly = new LiveBoardEntityDto { EntityId = 202, CardId = yeti, Attack = 4, Health = 5 };
            var request = Request("DRUID", [hand]);
            request.OwnBoard = [location, friendly];

            var owner = Fair(Build(request)).FingerprintGame.Player1;
            var handCard = owner.HandZone.Single().Card;
            Assert(handCard[GameTag.MODULAR_ENTITY_PART_1] == first && handCard[GameTag.MODULAR_ENTITY_PART_2] == second &&
                handCard.Power.LocationActivation.Target == LocationTargetKind.Minion,
                "Elise's location in hand lost its components or minion targeting");
            var target = owner.BoardZone.Single(m => m.Card.Id == yeti);
            var activations = ActivationOptions(owner).ToArray();
            Assert(activations.Length == 1 && activations[0].Target?.Id == target.Id,
                "Elise's location should offer exactly one activation targeting the friendly minion");

            request.OwnBoard = [location];
            request.EnemyBoard = [friendly];
            Assert(!ActivationOptions(Fair(Build(request)).FingerprintGame.Player1).Any(),
                "Elise's location offered activation without a friendly minion");

            request.OwnBoard = [];
            request.EnemyBoard = [location, friendly];
            var restored = Build(request).Player2.BoardZone.GetLocations().Single().Card;
            Assert(restored[GameTag.MODULAR_ENTITY_PART_1] == first && restored[GameTag.MODULAR_ENTITY_PART_2] == second &&
                restored.Power.LocationActivation.Target == LocationTargetKind.Minion,
                "Elise's location on the enemy board lost its components or minion targeting");

            foreach (int invalid in new[] { 0, int.MaxValue, second, 117784 })
            {
                hand.ModularPart1 = location.ModularPart1 = invalid;
                var game = Build(request);
                Assert(IsBase(game.Player1.HandZone.Single().Card) && IsBase(game.Player2.BoardZone.GetLocations().Single().Card),
                    $"invalid Elise component {invalid} did not fall back to the base location");
            }
            Console.WriteLine("advisor-live-smoke: Elise live composite location passed");

            static IEnumerable<PlayerTask> ActivationOptions(Controller owner) =>
                owner.Options().Where(t => t.PlayerTaskType == PlayerTaskType.ACTIVATE_LOCATION && t.Source.Card.Id == body);

            static bool IsBase(Card card) => card.Id == body && card[GameTag.MODULAR_ENTITY_PART_1] == 0 &&
                card[GameTag.MODULAR_ENTITY_PART_2] == 0 && card.Power.LocationActivation.Target == LocationTargetKind.None;
        }

        void VerifyCthunLiveProgress()
        {
            var request = Request("WARRIOR", []);
            request.OwnBoard = [new LiveBoardEntityDto { EntityId = 202, CardId = "BE_013", Attack = 6, Health = 6 }];
            request.OwnCthunUsedAbilities = ["BE_013t1", "BE_013t2", "BE_013t3", "BE_013t4"];
            var game = Build(request);
            Assert(CthunRules.Progress(game.Player1) == 15, "C'Thun did not import all four global abilities");
            var progress = Encode(Fair(game)).Tokens.Single(token => token.CardId == "GLOBAL_CTHUN_PROGRESS");
            Assert(progress.Attrs[15..19].SequenceEqual([1f, 1f, 1f, 1f]) &&
                (progress.CompIds?.Length ?? 0) == 0 && (progress.CompRoles?.Length ?? 0) == 0,
                "completed C'Thun progress had incorrect bits or remaining abilities");
            Assert(OldGodRules.Activate(game.Player1, game.Player1.BoardZone.Single()),
                "C'Thun could not activate its on-board ability");
            Choose(game, summonAbility);
            var fanatics = game.Player1.BoardZone.Where(minion => minion.Card.Id == fanatic).ToArray();
            Assert(fanatics.Length == 2 && fanatics.All(minion => minion.AttackDamage == 8 && minion.Health == 8),
                "completed C'Thun progress did not summon two 8/8 Fanatics");

            request.OwnCthunUsedAbilities = ["BE_013t1", "BE_013t2", "BE_013t4"];
            progress = Encode(Fair(Build(request))).Tokens.Single(token => token.CardId == "GLOBAL_CTHUN_PROGRESS");
            Assert(progress.Attrs[15..19].SequenceEqual([1f, 1f, 0f, 1f]) &&
                progress.CompIds.SequenceEqual(["BE_013t6"]) && progress.CompRoles.SequenceEqual([3]),
                "partial C'Thun progress did not expose its remaining Glare ability");

            request.OwnCthunUsedAbilities = [];
            request.OwnCthunDiscount = 2;
            request.EnemyCthunUsedAbilities = ["BE_013t6", "BE_013t3", "unknown"];
            request.EnemyCthunDiscount = -1;
            game = Build(request);
            var encoded = Encode(Fair(game));
            progress = encoded.Tokens.Single(token => token.CardId == "GLOBAL_CTHUN_PROGRESS" && token.Zone == 6);
            Assert(progress.Attrs[10] == 0.2f && progress.Attrs[15..19].SequenceEqual([0f, 0f, 0f, 0f]) &&
                progress.CompIds.SequenceEqual(["BE_013t1", "BE_013t2", "BE_013t6", "BE_013t4"]),
                "a discount alone did not emit C'Thun progress");
            var enemy = encoded.Tokens.Single(token => token.CardId == "GLOBAL_CTHUN_PROGRESS" && token.Zone == 7);
            Assert(CthunRules.Progress(game.Player2) == 4 && enemy.Attrs[10] == 0,
                "enemy C'Thun did not deduplicate alias bits or clamp a negative discount");
            Console.WriteLine("advisor-live-smoke: C'Thun live progress passed");
        }

        void VerifyCthunLiveAbilityChoice()
        {
            const string missiles = "BE_013t1", buff = "BE_013t2", glare = "BE_013t3", glareAlias = "BE_013t6";
            var request = Request("WARRIOR", [Hand(crocolisk)], [yeti, yeti]);
            request.OwnHero.Damage = 8;
            request.OwnBoard = [Board(202), Board(203)];
            request.EnemyBoard = [Board(302), Board(303), Board(304), Board(305)];
            request.EnemyBoard[2].Stealth = true;
            request.EnemyBoard[3].Immune = true;
            request.ChoiceType = "GENERAL";
            request.ChoiceSource = arcaneSeal;
            request.ChoiceOptions = new[] { missiles, buff, glare, summonAbility }
                .Select((id, index) => Hand(id, 400 + index)).ToArray();

            Assert(CthunRules.IsAbility(glareAlias) && !CthunRules.IsAbility(fanatic), "incorrect C'Thun ability IDs");
            foreach (int previousMask in new[] { 0, 0b0001 })
            {
                request.OwnCthunUsedAbilities = previousMask == 0 ? [] : [missiles];
                foreach (var (id, bit) in new[] { (missiles, 1), (buff, 2), (glare, 4), (glareAlias, 4), (summonAbility, 8) })
                {
                    var game = Build(request);
                    var own = game.Player1;
                    Assert(CthunRules.Progress(own) == previousMask, "C'Thun test failed to import the starting ledger");
                    var targets = CthunRules.LiveGlareTargets(game, own);
                    Assert(targets.SequenceEqual(game.Player2.BoardZone.Take(2)), "Glare offered an ineligible character or missed an enemy minion");
                    var target = (Minion)targets[0];
                    Assert(!CthunRules.TrySimulateLiveAbility(game, own, fanatic), "Fanatic resolved as a C'Thun ability");
                    Assert(CthunRules.TrySimulateLiveAbility(game, own, id, bit == 4 ? target : null), $"failed to simulate {id}");
                    Assert(CthunRules.Progress(own) == (previousMask | bit), $"{id} set the wrong C'Thun ledger bits");
                    Assert(own.HandZone.Single().Card.Id == crocolisk &&
                        game.IdEntityDic.Values.Where(e => CthunRules.IsAbility(e.Card.Id)).Single()[GameTag.ZONE] == (int)Zone.REMOVEDFROMGAME,
                        $"{id} leaked the temporary ability entity into hand or play");
                    switch (bit)
                    {
                        case 1:
                            Assert(game.Player2.Hero.Damage + game.Player2.BoardZone.Sum(m => m.Damage) == 6,
                                "C'Thun missiles did not deal six total damage");
                            break;
                        case 2:
                            Assert(own.BoardZone.Count == 2 && own.BoardZone.All(m => m.AttackDamage == 6 && m.Health == 9),
                                "C'Thun failed to give two distinct friendlies +2/+2");
                            break;
                        case 4:
                            Assert(target.Damage == 5 && own.Hero.Damage == 3, "Glare did not deal and heal five damage");
                            break;
                        case 8:
                            var summoned = own.BoardZone.Where(m => m.Card.Id == fanatic).ToArray();
                            Assert(summoned.Length == 2 && summoned.All(m => m.AttackDamage == 2 && m.Health == 2),
                                "C'Thun did not summon two 2/2 Fanatics");
                            break;
                    }
                }
            }

            var normalBoard = request.OwnBoard;
            request.OwnBoard = [Board(202)];
            var oneFriendly = Build(request);
            Assert(CthunRules.TrySimulateLiveAbility(oneFriendly, oneFriendly.Player1, buff) &&
                oneFriendly.Player1.BoardZone.Single() is { AttackDamage: 6, Health: 9 },
                "C'Thun should buff a lone friendly minion once");
            request.OwnBoard = Enumerable.Range(202, 6).Select(Board).ToArray();
            var oneSlot = Build(request);
            Assert(CthunRules.TrySimulateLiveAbility(oneSlot, oneSlot.Player1, summonAbility) &&
                oneSlot.Player1.BoardZone.Count == 7 && oneSlot.Player1.BoardZone.Count(m => m.Card.Id == fanatic) == 1,
                "C'Thun's temporary ability occupied the last board slot or summoned past the board limit");
            request.OwnBoard = normalBoard;

            request.ChoiceOptions[2] = Hand(glareAlias, 402);
            var ranked = ChooseLive(states =>
            {
                Assert(states.Length == 19, "expected 8 missile worlds, 8 buff worlds, 2 Glare targets and 1 summon");
                for (int i = 0; i < states.Length; i++)
                {
                    var state = states[i];
                    int bit = i < 8 ? 1 : i < 16 ? 2 : i < 18 ? 4 : 8;
                    var progress = state.Tokens.Single(t => t.CardId == "GLOBAL_CTHUN_PROGRESS" && t.Zone == 6);
                    Assert(progress.Attrs[15..19].SequenceEqual(Enumerable.Range(0, 4).Select(b => (float)(((bit | 1) >> b) & 1))) &&
                        state.Tokens.All(t => !CthunRules.IsAbility(t.CardId)) && state.OwnDeck.Single().Count == 2,
                        "C'Thun choice encoded incorrect progress, ability entities or deck counts");
                }
                return Enumerable.Range(0, states.Length).Select(i => (float)i).ToArray();
            });
            Assert(Score(missiles) == 3.5 && Score(buff) == 11.5 && Score(glareAlias) == 17 && Score(summonAbility) == 18,
                "C'Thun choices used the wrong score aggregation");

            request.EnemyBoard = [Board(302)];
            request.EnemyHero.Damage = 26;
            ranked = ChooseLive(states => new float[states.Length]);
            Assert(Score(missiles) is > 0 and < 12 && !Lethal(missiles), "a partly lethal missile roll was marked guaranteed lethal");

            request.EnemyBoard = [];
            request.EnemyHero.Damage = 24;
            ranked = ChooseLive(states =>
            {
                Assert(states.Length == 18 && states[16].Tokens.Single(t => t.CardId == "GLOBAL_CTHUN_PROGRESS").Attrs[17] == 1,
                    "targetless Glare did not produce a sample with its ledger bit");
                return new float[states.Length];
            });
            Assert(Score(missiles) == 12 && Lethal(missiles), "guaranteed immediate missile lethal was not recognized");
            Console.WriteLine("advisor-live-smoke: C'Thun live ability choice passed");

            static LiveBoardEntityDto Board(int id) => new() { EntityId = id, CardId = yeti, Attack = 4, Health = 7 };

            double Score(string id) => ranked[id].GetProperty("score").GetDouble();
            bool Lethal(string id) => ranked[id].GetProperty("lethal").GetBoolean();

            Dictionary<string, System.Text.Json.JsonElement> ChooseLive(Func<AutoState[], float[]> values)
            {
                int calls = 0;
                var result = AutoAdvisorChoose(request, meta, null, null, new BrainOptions(), (states, _) =>
                {
                    calls++;
                    return values(states);
                }, "smoke", 0, System.Diagnostics.Stopwatch.StartNew());
                Assert(calls == 1, "C'Thun choice did not use a single evaluation batch");
                return System.Text.Json.JsonSerializer.SerializeToElement(result).GetProperty("options").EnumerateArray()
                    .ToDictionary(option => option.GetProperty("cardId").GetString());
            }
        }

        void VerifyHandManaLiveProgress()
        {
            var merithra = Hand("CATA_140");
            var broodwatcher = Hand("CATA_132", 101);
            merithra.ScriptData1 = broodwatcher.ScriptData1 = 1;
            var request = Request("DRUID", [merithra, broodwatcher, Hand("CS2_172", 102)]);
            var fair = Fair(Build(request));
            var cache = new TurnEvalCache(fair, fair.FingerprintGame.Player1, null, new BrainOptions());
            Check(fair, false, 24, 7, cache);

            var other = fair.FingerprintGame.Player1.HandZone.Single(card => card.Card.Id == "CS2_172");
            var after = fair.Apply(BotAction.From(PlayOption(fair.FingerprintGame.Player1.Options(), other.Id)));
            Check(after, true, 26, 9, cache);
            cache.ReleaseTokens();

            merithra.PoweredUp = broodwatcher.PoweredUp = true;
            Check(Fair(Build(request)), true, 25, 8);
            Console.WriteLine("advisor-live-smoke: Merithra and Broodwatcher live progress and glow passed");

            void Check(FairBotState state, bool powered, int merithraSpent, int broodwatcherSpent, TurnEvalCache evalCache = null)
            {
                var game = state.FingerprintGame;
                var player = game.Player1;
                var encoded = Encode(state, evalCache);
                foreach (var (id, spent) in new[] { (merithra.CardId, merithraSpent), (broodwatcher.CardId, broodwatcherSpent) })
                {
                    var card = player.HandZone.Single(entity => entity.Card.Id == id);
                    Assert(game.HistoryFacts.Query.ManaSpentWhileHolding(card.Id, player.Id) == spent &&
                        PoweredUp.IsMet(card) == powered &&
                        encoded.Tokens.Single(token => token.Zone == 3 && token.CardId == id).Attrs[35] == (powered ? 1f : 0f),
                        $"{id} did not sync {spent} mana spent or its PoweredUp hand attribute");
                }
            }
        }

        void VerifyGlobalLiveProgress()
        {
            var request = Request("DRUID", []);
            request.OwnHeraldProgress = 3;
            request.OwnHeraldProfile = (int)CardClass.DRUID;
            request.OwnImbue = 2;
            request.OwnCorpsesSpent = 12;
            request.OwnHeroPortal = 5;
            request.OwnSpellSchools = [1, 4, 4, 0, 8];
            request.OwnHero.SpellsPlayedThisGame = 5;
            request.OwnDrSummons = 4;
            request.EnemyHeraldProgress = 99;
            request.EnemyHeraldProfile = (int)CardClass.MAGE;
            request.EnemyImbue = 99;
            request.EnemyCorpsesSpent = 600;
            request.EnemyHeroPortal = 7;
            request.EnemyDrSummons = 200;
            request.EnemySpellSchools = [7];
            request.EnemyHero.SpellsPlayedThisGame = 2;
            request.EnemyDeadMinions = ["WON_310", fanatic];
            var game = Restore(Build(request));
            Assert(game.Player1[HeraldRules.Profile] == (int)CardClass.DRUID &&
                game.Player1[GameTag.CORPSES_SPENT_THIS_GAME] == 12 && game.Player1.Hero[(GameTag)4717] == 5 &&
                game.Player2[HeraldRules.Progress] == 32 && game.Player2[HeraldRules.Profile] == (int)CardClass.MAGE &&
                game.Player2[GameTag.IMBUE] == 32 && game.Player2[GameTag.CORPSES_SPENT_THIS_GAME] == 512 &&
                game.Player2.Hero[(GameTag)4717] == 7 && game.Player2[(GameTag)32702] == 128,
                "live global tags did not survive snapshot restore");
            Assert(game.Player2.GraveyardZone.Any(entity => entity.Card.Id == fanatic) &&
                game.Player1.GraveyardZone.All(entity => entity.Card.Id != fanatic) &&
                game.HistoryFacts.Query.Deaths().Any(death => death.ControllerId == game.Player2.Id && death.DbfId == Cards.FromId(fanatic).AssetId),
                "enemy dead minions were not attributed to the enemy");
            var casts = game.HistoryFacts.Query.Casts().Where(cast => cast.ControllerId == game.Player1.Id).ToArray();
            Assert(casts.Length == 5 && casts.All(cast => cast.Turn == game.Turn - 1 &&
                cast.CasterKind == HistoryCastKind.LiveSnapshot && !cast.DefinitionKnown) &&
                casts.Select(cast => cast.SpellSchool).Order().SequenceEqual([0, 0, 0, 1, 4]),
                "live spell casts did not reconstruct the distinct schools and total");

            var fair = Fair(game);
            var cache = new TurnEvalCache(fair, fair.FingerprintGame.Player1, null, new BrainOptions());
            var encoded = Encode(fair, cache);
            var dense = encoded.Dense128;
            Assert(dense.Length == 128 && dense[110] == 0.75f && dense[112] == 0.4f &&
                dense[114] == 0.4f && dense[116] == 0.5f && dense[118] == 2f / 7 &&
                dense[117] == 0.2f && dense[119] == 1f / 7 && dense[121] >= 1f / 15,
                "live global progress did not reach the expected dense features");
            var schools = encoded.Tokens.Single(token => token.CardId == "GLOBAL_SPELL_SCHOOLS" && token.Zone == 6);
            Assert(schools.Attrs.Length == 44 && schools.Attrs[15..22].SequenceEqual([1f, 0f, 0f, 1f, 0f, 0f, 0f]),
                "live spell school bits did not reach the token");
            request.OwnSpellSchools = [2, 7];
            schools = Encode(Fair(Build(request)), cache).Tokens.Single(token => token.CardId == "GLOBAL_SPELL_SCHOOLS" && token.Zone == 6);
            Assert(schools.Attrs[15..22].SequenceEqual([0f, 1f, 0f, 0f, 0f, 0f, 1f]),
                "school masks with equal populations collided in the effect token cache");
            cache.ReleaseTokens();
            Console.WriteLine("advisor-live-smoke: live global progress, snapshot, and token cache passed");
        }

        static FairBotState Fair(Game game) => FairBotState.Create(game, 1, 17, DeckStyle.Control);

        static AutoState Encode(FairBotState state, TurnEvalCache cache = null) =>
            EncodeAutoState(state.FingerprintGame, state.FingerprintGame.Player1, state.Facts, [], new double[12],
                0, out _, cache: cache);

        void VerifyUnknownDeadMinions()
        {
            var request = Request("MAGE", []);
            request.OwnDeadMinions = ["CATA_131", "WON_310", "UNKNOWN_XYZ_999"];
            var game = Build(request);
            Assert(game != null, "unknown live dead minions stopped snapshot construction");
            Console.WriteLine("advisor-live-smoke: unknown dead minions passed");
        }

        void VerifyUnknownHandMinionFallback()
        {
            var request = Request("MAGE", [new LiveHandCardDto {
                EntityId = 704, CardId = "WON_310", CardType = "MINION", Cost = 3,
                Attack = 4, Health = 5, Taunt = true
            }]);
            var warnings = new List<string>();
            var game = BuildLiveSnapshot(request, meta, warnings, out _);
            var hand = game.Player1.HandZone.Single();
            Assert(hand.Card.Id == "CS2_182" && hand is Minion minion && hand.Cost == 3 &&
                minion.AttackDamage == 4 && minion.Health == 5 && minion.HasTaunt,
                "unknown hand minion did not use the live 3-cost 4/5 Taunt fallback");
            Assert(game.Player1.Options().Any(option => option.PlayerTaskType == PlayerTaskType.PLAY_CARD &&
                option.Source.Id == hand.Id), "unknown hand minion was not playable");
            Assert(warnings.Count == 1 && warnings[0].Contains("已按白板属性近似", StringComparison.Ordinal),
                "unknown hand minion did not emit the approximation warning");
            Console.WriteLine("advisor-live-smoke: unknown hand minion fallback passed");
        }

        void VerifyFelwoodTreantLiveProgress()
        {
            var ready = new LiveHandCardDto {
                EntityId = 701, CardId = "CATA_131", Cost = Cards.FromId("CATA_131").Cost,
                PoweredUp = true, ScriptData2 = 1
            };
            var partial = new LiveHandCardDto {
                EntityId = 702, CardId = "CATA_131", Cost = Cards.FromId("CATA_131").Cost,
                ScriptData1 = 2
            };
            var request = Request("MAGE", [ready, partial]);
            request.OwnHero.BaseMana = 4;
            request.OwnHero.MaxMana = 10;
            var game = Build(request);
            var treants = game.Player1.HandZone.Where(card => card.Card.Id == "CATA_131").ToArray();
            var progress = treants.Select(card => game.HistoryFacts.Query.ManaSpentWhileHolding(card.Id, game.Player1.Id)).Order().ToArray();
            Assert(progress.SequenceEqual([2, 4]),
                $"live Felwood Treant history did not restore 4/2 mana progress: [{string.Join(',', progress)}]");
            Play(game, treants.Single(card => game.HistoryFacts.Query.ManaSpentWhileHolding(card.Id, game.Player1.Id) == 4).Id);
            Assert(game.Player1.BaseMana == 5, "charged Felwood Treant did not grant a permanent empty crystal");

            request = Request("MAGE", [
                new LiveHandCardDto {
                    EntityId = 703, CardId = "CATA_131", Cost = Cards.FromId("CATA_131").Cost,
                    ScriptData1 = 2
                }
            ]);
            request.OwnHero.BaseMana = 4;
            game = Build(request);
            Play(game, game.Player1.HandZone.Single().Id);
            Assert(game.Player1.BaseMana == 4, "partially charged Felwood Treant granted a permanent crystal early");

            request = Request("MAGE", [
                new LiveHandCardDto {
                    EntityId = 704, CardId = "CATA_131", Cost = Cards.FromId("CATA_131").Cost,
                    ScriptData1 = 2
                },
                Hand("CS2_172", 705)
            ]);
            request.OwnHero.BaseMana = 4;
            game = Build(request);
            var dynamicTreant = game.Player1.HandZone.Single(card => card.Card.Id == "CATA_131");
            Assert(game.HistoryFacts.Query.ManaSpentWhileHolding(dynamicTreant.Id, game.Player1.Id) == 2,
                "partial live Felwood Treant progress was not recorded");
            Play(game, game.Player1.HandZone.Single(card => card.Card.Id == "CS2_172").Id);
            Assert(game.HistoryFacts.Query.ManaSpentWhileHolding(dynamicTreant.Id, game.Player1.Id) == 4,
                "live Felwood Treant did not accumulate later mana spent while held");
            Play(game, game.Player1.HandZone.Single(card => card.Card.Id == "CATA_131").Id);
            Assert(game.Player1.BaseMana == 5,
                "Felwood Treant did not charge from two mana spent while held");
            Console.WriteLine("advisor-live-smoke: Felwood Treant live progress passed");
        }

        void VerifyTargetChoiceSimulation()
        {
            var heroRequest = Request("MAGE", []);
            heroRequest.OwnHero.EntityId = 901;
            heroRequest.EnemyHero = new LiveHeroDto { EntityId = 902, Class = "MAGE", BaseHealth = 5 };
            var ids = new Dictionary<int, int>();
            var heroGame = BuildLiveSnapshot(heroRequest, meta, [], out _, ids);
            Assert(TrySimulateTargetChoice(heroGame, ids, 902, "BE_204", "BE_013t3") &&
                heroGame.State == State.COMPLETE && heroGame.Player1.PlayState == PlayState.WON,
                "C'Thun Deal 5 did not kill a 5-health enemy hero");

            var minionRequest = Request("MAGE", []);
            minionRequest.EnemyBoard = [new LiveBoardEntityDto { EntityId = 903, CardId = "BE_204", Attack = 5, Health = 5 }];
            ids = new Dictionary<int, int>();
            var minionGame = BuildLiveSnapshot(minionRequest, meta, [], out _, ids);
            Assert(TrySimulateTargetChoice(minionGame, ids, 903, "BE_204", "BE_013t3") &&
                minionGame.Player2.BoardZone.All(m => m.Id != ids.First(p => p.Value == 903).Key),
                "C'Thun Deal 5 did not remove a lethal 5/5 minion");

            var shieldRequest = Request("MAGE", []);
            shieldRequest.EnemyBoard = [new LiveBoardEntityDto { EntityId = 904, CardId = "BE_204", Attack = 5, Health = 5, DivineShield = true }];
            ids = new Dictionary<int, int>();
            var shieldGame = BuildLiveSnapshot(shieldRequest, meta, [], out _, ids);
            Assert(TrySimulateTargetChoice(shieldGame, ids, 904, "BE_204", "BE_013t3") &&
                shieldGame.Player2.BoardZone.Single().HasDivineShield == false && shieldGame.Player2.BoardZone.Single().Health == 5,
                "C'Thun Deal 5 did not pop Divine Shield cleanly");
            Console.WriteLine("advisor-live-smoke: target choice damage pipeline passed");
        }

        void VerifyDormantLiveSync()
        {
            var request = Request("DRUID", []);
            request.OwnBoard = [new LiveBoardEntityDto {
                EntityId = 601, CardId = "CORE_GIL_531", Attack = 3, Health = 4,
                Enchantments = ["JAIL_850e2"]
            }];
            request.EnemyBoard = [
                new LiveBoardEntityDto { EntityId = 602, CardId = "JAIL_850", Attack = 1, Health = 3 },
                new LiveBoardEntityDto {
                    EntityId = 603, CardId = "CORE_UNG_809", Attack = 1, Health = 2,
                    Dormant = 1, DormantTurns = 1, Enchantments = ["JAIL_850e2", "JAIL_850e"]
                }
            ];
            var game = Build(request);
            var dormant = game.Player2.BoardZone.Single(card => card.Card.Id == "CORE_UNG_809");
            var awake = game.Player1.BoardZone.Single(card => card.Card.Id == "CORE_GIL_531");
            Assert(dormant.IsDormant && dormant.Untouchable && DormantRules.HasState(dormant),
                "live dormant minion did not receive DormantRules state");
            Assert(awake.AttackDamage == 3 && awake.Health == 4,
                "awake minion with hidden dormant buff was double-buffed");
            Assert(game.Process(EndTurnTask.Any(game.Player1)) && game.Process(EndTurnTask.Any(game.Player2)),
                "could not advance through dormant minion's turn");
            dormant = game.Player2.BoardZone.Single(card => card.Card.Id == "CORE_UNG_809");
            Assert(!dormant.IsDormant && !dormant.Untouchable && dormant.AttackDamage == 4 && dormant.Health == 5,
                "live dormant minion did not awaken with its hidden +3/+3 buff");
        }

        void VerifyStoredTreantAndOldGodAlias()
        {
            var stored = Hand("MEND_046t");
            stored.StoredSpellCardId = "TLC_230";
            stored.ScriptData1 = 987654;
            var request = Request("DRUID", [stored]);
            request.EnemyBoard = [new LiveBoardEntityDto { EntityId = 201, CardId = "TIME_035", Attack = 3, Health = 3 }];
            var game = Build(request);
            var treant = game.Player1.HandZone.Single();
            Assert(PayloadRules.Entries(treant, 1).FirstOrDefault()?.Card?.Id == "TLC_230" &&
                treant[GameTag.TAG_SCRIPT_DATA_NUM_1] != stored.ScriptData1,
                "Bashana Treant did not rebuild its carved spell payload");
            Assert(game.Player1.Options().OfType<PlayCardTask>().Any(task => task.Target?.Card?.Id == "TIME_035"),
                "Bashana Treant did not expose the carved spell's legal minion target");

            request = Request("WARRIOR", []);
            request.OwnBoard = [new LiveBoardEntityDto { EntityId = 202, CardId = "BE_013", Attack = 6, Health = 6 }];
            game = Build(request);
            var cthun = game.Player1.BoardZone.Single();
            game.SyncLiveOldGodState(cthun, ["BE_013t3"], 0);
            Assert((cthun[(GameTag)32700] & (1 << 2)) != 0,
                "retail BE_013t3 did not mark engine BE_013t6 used");

            var burnLog = new AutoEventLog(1);
            burnLog.SeedHistory([new AutoEvent(7, 1, 13, true, "BE_014", "CATA_131", 1, new float[6])], 7);
            var opponentView = burnLog.FromOtherSeat().Single();
            Assert(opponentView.EventType == 13 && !opponentView.IsOwn && opponentView.SourceCardId == "BE_014" &&
                opponentView.TargetCardId == "CATA_131" && opponentView.TargetSide == 2,
                "burned-card history did not remain public across seat projection");
        }

        void VerifyCthunDruid()
        {
            const string label = "\u514B\u82CF\u6069\u5FB7";
            const string code = "AAECAaHDAwzTngap9QahgQfDgwevhwesiAeCmAfosQfgwAfiwAflxAfziQgJrp8EiIMHqq8HrK8HvrIH18AH1+kH+4kIt4wIAAA=";
            var deck = ImportedDeck.Parse(label, code, meta);
            Assert(deck is { Hero.Class: CardClass.DRUID, Format: FormatType.FT_STANDARD, Main.Length: 30 } &&
                deck.Main.All(card => card.Implemented), "C'Thun Druid should import 30 implemented Standard cards");
            foreach (var cardId in new[] { arcaneSeal, "MEND_046", "FIR_907" })
                Assert(deck.Main.Any(card => card.Id == cardId), $"C'Thun Druid is missing {cardId}");

            var remaining = deck.Main.Select(card => card.Id).ToList();
            remaining.Remove(arcaneSeal);
            var request = Request("DRUID", [Hand(arcaneSeal)], remaining.ToArray());
            request.DeckCode = code;
            request.OwnHero.BaseMana = 5;
            var game = Build(request);
            Assert(game.Player1.DeckZone.Select(card => card.Card.Id).Order().SequenceEqual(remaining.Order()),
                "C'Thun Druid snapshot replaced or dropped a deck card");
            var seal = game.Player1.HandZone.Single();
            Assert(PoweredUp.IsMet(seal), "Arcane Seal did not detect the imported starting C'Thun");
            Play(game, seal.Id);
            Assert(game.Player1.BaseMana == 6 && game.Player1.RemainingMana == 0,
                "C'Thun Druid Arcane Seal did not grant an empty Mana Crystal");
            ResolveSummonChoice(game);
            Console.WriteLine($"advisor-live-smoke: {label} imported and simulated with 0 warnings");
        }

        void VerifyTreasureFiend()
        {
            var game = Build(Request("WARLOCK", [Hand(treasureFiend), Hand(yeti, 101)], [yeti, yeti]));
            var player = game.Player1;
            int unbound = player.HandZone[1].Id;
            Play(game, player.HandZone[0].Id);
            var bound = player.HandZone.Where(c => c.Id != unbound).Select(c => c.Id).ToArray();
            Assert(bound.Length == 2 && player.DeckZone.Count == 0, "Treasure Fiend did not draw its pair");

            var fair = FairBotState.Create(game, player.PlayerId, 17, DeckStyle.Control);
            for (int i = 0; i < bound.Length; i++)
            {
                int played = bound[i], discarded = bound[1 - i];
                var options = fair.FingerprintGame.Player1.Options();
                var branched = fair.Apply(BotAction.From(PlayOption(options, played))).FingerprintGame;
                AssertDiscard(branched, played, discarded);

                foreach (var restored in new[] { game.CloneExact(), Restore(game) })
                {
                    Play(restored, played);
                    AssertDiscard(restored, played, discarded);
                }
            }
            Assert(player.HandZone.Count == 3 && fair.FingerprintGame.Player1.HandZone.Count == 3,
                "Treasure Fiend changed the original hand while testing a branch");

            var missingPartner = game.CloneExact();
            Generic.DiscardBlock(missingPartner.Player1, missingPartner.Player1.HandZone.Single(c => c.Id == bound[0]));
            Play(missingPartner, bound[1]);
            AssertDiscard(missingPartner, bound[1], bound[0]);

            var nearlyFull = Build(Request("WARLOCK",
                [Hand(treasureFiend), .. Enumerable.Range(101, 9).Select(i => Hand(yeti, i))], [yeti, yeti]));
            var initialIds = nearlyFull.Player1.HandZone.Select(c => c.Id).ToHashSet();
            Play(nearlyFull, nearlyFull.Player1.HandZone[0].Id);
            var drawn = nearlyFull.Player1.HandZone.Single(c => !initialIds.Contains(c.Id));
            Play(nearlyFull, drawn.Id);
            Assert(nearlyFull.Player1.HandZone.Count == 9, "a burned draw bound or discarded an unrelated card");

            void AssertDiscard(Game branch, int played, int discarded)
            {
                var owner = branch.Player1;
                Assert(owner.BoardZone.Any(c => c.Id == played) && owner.GraveyardZone.Any(c => c.Id == discarded) &&
                    owner.HandZone.Select(c => c.Id).SequenceEqual([unbound]),
                    "Treasure Fiend did not discard only the other bound entity");
                Assert(owner.AppliedEnchantments?.Any(e => e.Card.Id == "BE_EVENT_103e") != true,
                    "Treasure Fiend did not clear the binding");
            }
        }

        void VerifyArcaneSeal()
        {
            var request = Request("DRUID", [Hand(arcaneSeal)]);
            request.OwnHero.BaseMana = 5;
            request.OwnDeckStartedWithCthun = true;
            var game = Build(request);
            var fair = FairBotState.Create(game, 1, 17, DeckStyle.Control);
            Assert(PoweredUp.IsMet(fair.FingerprintGame.Player1.HandZone.Single()),
                "Arcane Seal lost the C'Thun start-deck condition in the fair clone");
            var after = fair.Apply(BotAction.From(PlayOption(fair.FingerprintGame.Player1.Options(),
                fair.FingerprintGame.Player1.HandZone.Single().Id))).FingerprintGame;
            Assert(after.Player1.BaseMana == 6 && after.Player1.RemainingMana == 0,
                "Arcane Seal needs to grant an empty Mana Crystal");
            ResolveSummonChoice(after);

            foreach (var (source, configure) in new (string Source, Action<AdvisorRequest> Configure)[]
            {
                ("deck code", live => live.DeckCode = "AAECAVAB84kIAAA="),
                ("remaining deck", live => live.OwnDeckRemaining = ["BE_013"]),
                ("hand", live => live.OwnHand = [Hand(arcaneSeal), Hand("BE_013", 101)]),
                ("board", live => live.OwnBoard = [new LiveBoardEntityDto { CardId = "BE_013", Attack = 6, Health = 6 }]),
                ("played cards", live => live.OwnPlayedCards = ["BE_013"]),
                ("last turn's plays", live => live.OwnLastTurnPlayedCards = ["BE_013"]),
                ("dead minions", live => live.OwnDeadMinions = ["BE_013"])
            })
            {
                var live = Request("DRUID", [Hand(arcaneSeal)]);
                configure(live);
                var seal = Build(live).Player1.HandZone.Single(card => card.Card.Id == arcaneSeal);
                Assert(PoweredUp.IsMet(seal), $"Arcane Seal lost the C'Thun condition from {source}");
            }

            request.OwnHero.BaseMana = 10;
            request.OwnDeckStartedWithCthun = false;
            request.OwnCthunUsedAbilities = ["BE_013t2"];
            game = Build(request);
            Assert(!PoweredUp.IsMet(game.Player1.HandZone.Single()), "Arcane Seal highlighted with only C'Thun ability progress");
            Play(game, game.Player1.HandZone.Single().Id);
            Assert(game.Player1.BaseMana == 10 && game.Player1.RemainingMana == 5 && game.Player1.Choice == null,
                "Arcane Seal exceeded the Mana Crystal cap or offered an unearned C'Thun choice");
        }

        void VerifyRemnant()
        {
            foreach (int armor in new[] { 2, 3, 4 })
            {
                var request = Request("WARRIOR", [Hand(remnant)]);
                request.OwnHero.Armor = armor;
                var game = Build(request);
                var source = game.Player1.HandZone.Single();
                Assert(PoweredUp.IsMet(source) == (armor >= 3), "Remnant highlighted at the wrong Armor threshold");
                Play(game, source.Id);
                Assert(game.Player1.Hero.Armor == (armor >= 3 ? armor - 3 : armor),
                    "Remnant paid an incorrect amount of Armor");
                if (armor >= 3) ResolveSummonChoice(game);
                else Assert(game.Player1.Choice == null, "Remnant offered a C'Thun choice with insufficient Armor");
            }
        }

        void ResolveSummonChoice(Game game)
        {
            Assert(game.Player1.Choice?.Choices.Select(id => game.IdEntityDic[id].Card.Id).Order()
                .SequenceEqual(["BE_013t1", "BE_013t2", "BE_013t3", summonAbility]) == true,
                "C'Thun did not offer its four abilities");
            Choose(game, summonAbility);
            Assert(game.Player1.Choice == null && game.Player1.BoardZone.Count(m => m.Card.Id == fanatic) == 2,
                "the chosen C'Thun ability did not summon two Faceless Fanatics");
        }

        void VerifyWhispers()
        {
            var game = Build(Request("ROGUE", [Hand(whispers), Hand(whispers, 101), Hand(titanBane, 102)],
                [titanBane, yeti, titanBane, yeti]));
            Play(game, game.Player1.HandZone[0].Id);
            Assert(game.Player1.HandZone.Count == 4 && game.Player1.DeckZone.Count == 2, "Whispers did not draw two cards");
            AssertCosts(game, 7);

            var fair = FairBotState.Create(game, 1, 17, DeckStyle.Control);
            AssertCosts(fair.FingerprintGame, 7);
            foreach (var next in new[] { game.CloneExact(), Restore(game) })
            {
                Play(next, next.Player1.HandZone.Single(c => c.Card.Id == whispers).Id);
                Assert(next.Player1.HandZone.Count == 5 && next.Player1.DeckZone.Count == 0,
                    "stacked Whispers did not draw its second pair");
                AssertCosts(next, 5);
                Assert(next.Process(EndTurnTask.Any(next.Player1)) && next.Process(EndTurnTask.Any(next.Player2)),
                    "could not advance to the next turn with Whispers active");
                AssertCosts(Restore(next), 5);
            }
            AssertCosts(game, 7);

            static void AssertCosts(Game state, int cost)
            {
                Assert(state.Player1.HandZone.Count(c => c.Card.Id == titanBane) >= 2 &&
                    state.Player1.HandZone.Where(c => c.Card.Id == titanBane).All(c => c.Cost == cost) &&
                    state.Player1.HandZone.Where(c => c.Card.Id == yeti).All(c => c.Cost == 4),
                    "Whispers applied the wrong discount to existing or newly drawn cards");
            }
        }

        void VerifyLivePlayerEnchantments()
        {
            var oldGodSync = Request("ROGUE", [Hand(aqir)], [titanBane, yeti]);
            oldGodSync.OwnActiveEnchantments = [new LiveActiveEnchantmentDto { EntityId = 900, CardId = "BE_EVENT_108e" }];
            var game = Build(oldGodSync);
            Play(game, game.Player1.HandZone.Single().Id);
            Assert(game.Player1.HandZone.Any(card => card.Card.Id == titanBane && card.Cost == 7),
                $"live BE_EVENT_108e was not restored before a newly drawn Old God (" +
                $"attachments={game.Player1.AppliedEnchantments?.Count ?? 0}, " +
                $"ids={string.Join(',', game.Player1.AppliedEnchantments?.Select(enchantment => enchantment.Card.Id) ?? [])}, " +
                $"costs={string.Join(',', game.Player1.HandZone.Select(card => $"{card.Card.Id}:{card.Cost}"))})");

            var bindingSync = Request("WARLOCK", [Hand(yeti, 501), Hand(crocolisk, 502)]);
            bindingSync.OwnActiveEnchantments = [new LiveActiveEnchantmentDto {
                EntityId = 901, CardId = "BE_EVENT_103e", ScriptData1 = 501, ScriptData2 = 502
            }];
            game = Build(bindingSync);
            int first = game.Player1.HandZone.Single(card => card.Card.Id == yeti).Id;
            int second = game.Player1.HandZone.Single(card => card.Card.Id == crocolisk).Id;
            Play(game, first);
            Assert(game.Player1.GraveyardZone.Any(card => card.Id == second) &&
                !game.Player1.HandZone.Any(card => card.Id == second) &&
                game.Player1.AppliedEnchantments?.Any(enchantment => enchantment.Card.Id == "BE_EVENT_103e") != true,
                "live BE_EVENT_103e did not bind rebuilt hand entities");
        }

        void VerifyWickerfangLegCopy()
        {
            var request = Request("DRUID", []);
            request.OwnBoard = [
                new LiveBoardEntityDto { EntityId = 301, CardId = "CATA_139", Attack = 6, Health = 6 },
                new LiveBoardEntityDto { EntityId = 302, CardId = "CATA_139t", Attack = 1, Health = 3 }
            ];
            var game = Build(request);
            var body = game.Player1.BoardZone.Single(card => card.Card.Id == "CATA_139");
            var leg = game.Player1.BoardZone.Single(card => card.Card.Id == "CATA_139t");
            new Enchant(Effects.Health_N(2)).ActivateTo(leg);
            Assert(body.AttackDamage == 6 && body.Health == 8,
                "Wickerfang copied an asymmetric +0/+2 leg gain onto both stats");
        }

        void VerifyFirstCorrupted()
        {
            var request = Request("PALADIN", [Hand(firstCorrupted), Hand(yeti, 101)]);
            var game = Build(request);
            var source = game.Player1.HandZone[0];
            Assert(!PoweredUp.IsMet(source), "The First Corrupted highlighted before a higher-Cost play");
            Play(game, game.Player1.HandZone[1].Id);
            var fair = FairBotState.Create(game, 1, 17, DeckStyle.Control);
            Assert(PoweredUp.IsMet(fair.FingerprintGame.Player1.HandZone.Single()),
                "The First Corrupted lost its qualifying hand residence in a fair clone");
            var after = fair.Apply(BotAction.From(PlayOption(fair.FingerprintGame.Player1.Options(), source.Id)))
                .FingerprintGame;
            var offers = after.Player1.Choice?.Choices.Select(id => after.IdEntityDic[id].Card).ToArray();
            var manifest = meta.Manifest.Standard.Single(member => member.CardId == firstCorrupted);
            var pastForms = manifest.DependencyIds.Select(Cards.FromId)
                .Where(card => !card.Collectible && card[(GameTag)1551] != 0).ToArray();
            var discoverableForms = pastForms.Where(card => card.Id != "DMF_117t2").ToArray();
            Assert(pastForms.Length == 31 && discoverableForms.Length == 30 && pastForms.All(card => card.Implemented),
                "The First Corrupted's pinned pool did not contain all 31 implemented forms");
            Assert(offers is { Length: 3 } &&
                offers.All(card => discoverableForms.Any(form => form.AssetId == card.AssetId)),
                "The First Corrupted did not Discover from the black-empire Past pool");
            Choose(after, offers[0].Id);
            Assert(after.Player1.HandZone.Single().Card.Id == offers[0].Id && after.Player1.Choice == null,
                "The First Corrupted did not grant the chosen card");

            request.OwnHand[1].Cost = request.OwnHand[0].Cost;
            game = Build(request);
            Play(game, game.Player1.HandZone[1].Id);
            Assert(!PoweredUp.IsMet(game.Player1.HandZone.Single()), "The First Corrupted counted an equal-Cost play");
            Play(game, game.Player1.HandZone.Single().Id);
            Assert(game.Player1.Choice == null, "The First Corrupted offered Discover after an equal-Cost play");

            game = Build(Request("PALADIN", [Hand(yeti)]));
            Play(game, game.Player1.HandZone.Single().Id);
            Generic.AddHandPhase(game.Player1, Entity.FromCard(game.Player1, Cards.FromId(firstCorrupted)));
            Assert(!PoweredUp.IsMet(game.Player1.HandZone.Single()), "The First Corrupted counted a play before entering hand");

            var highlighted = Hand(firstCorrupted);
            highlighted.PoweredUp = true;
            game = Build(Request("PALADIN", [highlighted]));
            Play(game, game.Player1.HandZone.Single().Id);
            Assert(game.Player1.Choice?.Choices.Count == 3,
                "The First Corrupted lost its live powered-up hand tag");

            game = Build(Request("PALADIN", [Hand("DMF_117t"), Hand(titanBane, 101)]));
            Play(game, game.Player1.HandZone.Single(card => card.Card.Id == titanBane).Id);
            Assert(game.Player1.HandZone.Any(card => card.Card.Id == "DMF_117t2"),
                "a second corruption did not transform DMF_117t into DMF_117t2");

            game = Build(Request("PALADIN", [Hand("DMF_124t"), Hand(titanBane, 101)]));
            Play(game, game.Player1.HandZone.Single(card => card.Card.Id == titanBane).Id);
            var growth = game.Player1.HandZone.Single(card => card.Card.Id == "DMF_124t");
            Assert(growth.AppliedEnchantments?.Any(enchantment => enchantment.Card.Id == "CATA_139te") == true,
                "Horrendous Growth did not retain a silenceable +1/+1 enchantment");
        }

        void VerifyFallenHorusath()
        {
            var nonMage = WheelRequest();
            nonMage.OwnHero.Class = "ROGUE";
            var nonMageGame = Build(nonMage);
            Assert(OfflineCardPools.Candidates(nonMageGame, nonMageGame.Player1.HeroClass,
                    OfflinePoolFilter.Random(type: CardType.MINION), 132665, PoolDestination.Summon).Count > 0 &&
                OfflineCardPools.Candidates(nonMageGame, nonMageGame.Player1.HeroClass,
                    OfflinePoolFilter.Random(type: CardType.SPELL), 132665).Count > 0,
                "Fallen Horusath's Any-class wheel pools were empty for a non-Mage controller");

            var effectCastGame = Build(WheelRequest());
            var effectSpell = (Spell)Entity.FromCard(effectCastGame.Player1, Cards.FromId("CS2_029"));
            new EffectContext(effectCastGame, effectCastGame.Player1.Id, effectCastGame.Player1.Hero.Id)
                .CastSpell(effectSpell.Id, HistoryCastKind.Effect);
            int effectCastsBefore = effectCastGame.HistoryFacts.Query.Casts()
                .Count(f => f.ControllerId == effectCastGame.Player1.Id &&
                    f.CasterKind == HistoryCastKind.Effect && f.Outcome == HistoryCastOutcome.Completed);
            effectCastGame.SetRandomSeed(Enumerable.Range(1, 4096).First(candidate =>
                new Util.DeepCloneableRandom(candidate).Next(100) == 76));
            Play(effectCastGame, effectCastGame.Player1.HandZone.Single(card => card.Card.Id == fallenHorusath).Id);
            Assert(effectCastGame.HistoryFacts.Query.Casts().Count(f => f.ControllerId == effectCastGame.Player1.Id &&
                    f.CasterKind == HistoryCastKind.Effect && f.Outcome == HistoryCastOutcome.Completed) == effectCastsBefore,
                "Mysterybox counted an effect-cast spell as a player spell");

            var request = WheelRequest();
            request.OwnPlayedCards = [];
            request.OpponentLastTurnOtherPlayedCards = [titanBane];
            var game = Build(request);
            Assert(!PoweredUp.IsMet(game.Player1.HandZone.Single()), "Horusath counted an opponent's Old God");
            Play(game, game.Player1.HandZone.Single().Id);
            Assert(game.Player1.BoardZone.Count == 2 && game.Player2.BoardZone.Count == 3 &&
                game.Player1.HandZone.Count == 0, "Horusath spun without a qualifying friendly Old God");

            // Exercise both endpoints of each probability interval through the normal play and RNG path.
            foreach (int roll in new[] { 0, 18, 19, 37, 38, 56, 57, 75, 76, 94, 95, 99 })
            {
                request = WheelRequest();
                if (roll == 76)
                    request.OwnHero.SpellsPlayedThisGame = 1;
                else if (roll == 94)
                    request.OwnHand = [.. request.OwnHand, Hand("GAME_005", 101)];
                game = Build(request);
                var sourceId = game.Player1.HandZone[0].Id;
                Assert(PoweredUp.IsMet(game.Player1.HandZone[0]), "Horusath ignored a previously played Old God");
                if (roll == 94)
                    Play(game, game.Player1.HandZone[1].Id);
                var seed = Enumerable.Range(1, 4096).First(candidate =>
                    new Util.DeepCloneableRandom(candidate).Next(100) == roll);
                game.SetRandomSeed(seed);
                Play(game, sourceId);
                var owner = game.Player1;
                var enemy = game.Player2;
                string outcome;
                bool matched;
                switch (roll)
                {
                    case < 19:
                        outcome = "Curse of Flesh";
                        matched = owner.BoardZone.IsFull && enemy.BoardZone.IsFull &&
                            owner.BoardZone.Count(m => m.IsRush) >= 5;
                        break;
                    case < 38:
                        outcome = "Devouring Hunger";
                        var body = owner.BoardZone.Count == 1 ? owner.BoardZone[0] : null;
                        matched = body?.Id == sourceId && body.AttackDamage == 16 && body.Health == 20 &&
                            enemy.BoardZone.Count == 0;
                        break;
                    case < 57:
                        outcome = "Hand of Fate";
                        matched = owner.HandZone.IsFull && owner.HandZone.All(c => c.Card.Type == CardType.SPELL && c.Cost == 0);
                        break;
                    case < 76:
                        outcome = "Mindflayer Goggles";
                        matched = enemy.BoardZone.Count == 0 && owner.BoardZone.Count == 5 &&
                            owner.BoardZone.Count(c => c.Card.Id == crocolisk) == 3;
                        break;
                    case < 95:
                        outcome = "Mysterybox";
                        matched = game.HistoryFacts.Query.Casts().Any(f => f.ControllerId == owner.Id &&
                            f.CasterKind == HistoryCastKind.Effect && f.Outcome == HistoryCastOutcome.Completed);
                        break;
                    default:
                        outcome = "Rod of Roasting";
                        matched = (owner.Hero.IsDead || enemy.Hero.IsDead) && game.State == State.COMPLETE;
                        break;
                }
                Assert(matched, $"Horusath roll {roll} did not resolve {outcome}");

                if (roll == 38)
                {
                    Assert(game.Process(EndTurnTask.Any(owner)) && game.Process(EndTurnTask.Any(enemy)) &&
                        owner.HandZone.Any(c => c.Cost > 0), "Hand of Fate's discount did not expire");
                }
            }

            AdvisorRequest WheelRequest()
            {
                var fixture = Request("MAGE", [Hand(fallenHorusath)]);
                fixture.OwnPlayedCards = [titanBane];
                fixture.OwnBoard = [new LiveBoardEntityDto { EntityId = 102, CardId = yeti, Attack = 4, Health = 5 }];
                fixture.EnemyBoard = Enumerable.Range(103, 3).Select(id =>
                    new LiveBoardEntityDto { EntityId = id, CardId = crocolisk, Attack = 2, Health = 3 }).ToArray();
                return fixture;
            }
        }

        Game Build(AdvisorRequest request)
        {
            var warnings = new List<string>();
            var game = BuildLiveSnapshot(request, meta, warnings, out _);
            Assert(warnings.Count == 0, string.Join("; ", warnings));
            return game;
        }

        Game Restore(Game game) => RestoreRetail372Snapshot(null, game.SaveSnapshot(), meta.Manifest);

        static AdvisorRequest Request(string heroClass, LiveHandCardDto[] hand, string[] deck = null) => new()
        {
            Turn = 7,
            IsOwnTurn = true,
            OwnHero = new LiveHeroDto { Class = heroClass, BaseMana = 10 },
            EnemyHero = new LiveHeroDto { Class = "MAGE" },
            OwnHand = hand,
            OwnDeckRemaining = deck,
            EnemyDeckCount = 1
        };

        static LiveHandCardDto Hand(string cardId, int id = 100) =>
            new() { EntityId = id, CardId = cardId, Cost = Cards.FromId(cardId).Cost };

        static PlayerTask PlayOption(IEnumerable<PlayerTask> options, int id) =>
            options.First(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source.Id == id);

        static void Play(Game game, int id) =>
            Assert(game.Process(PlayOption(game.Player1.Options(), id)), $"could not play entity {id}");

        static void Choose(Game game, string cardId)
        {
            var decision = game.GetPendingDecisions().Single(d => d.ControllerId == game.Player1.Id);
            int entityId = decision.Options.Single(option => game.IdEntityDic[option.EntityId].Card.Id == cardId).EntityId;
            Assert(game.TryAnswer(new DecisionAnswer(decision.Id, decision.ControllerId, [entityId]), out var error),
                $"could not choose {cardId}: {error}");
        }

        static void Assert(bool condition, string reason)
        {
            if (!condition) throw new InvalidOperationException($"37.2.2 Standard smoke: {reason}");
        }
    }

    [UnsafeAccessor(UnsafeAccessorKind.StaticMethod, Name = "LoadSnapshotWithPools")]
    private static extern Game RestoreRetail372Snapshot(Game _, byte[] data,
        OfflinePoolManifest pools, GameConfig config = null);
}
