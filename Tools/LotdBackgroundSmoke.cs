using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.Loader;
using System.Text.Json;
using YGOPortable.AI;
using YGOPortable.Core;
using YGOPortable.Editor;

static class LotdBackgroundSmoke
{
    public class Deck
    {
        public string name { get; set; }
        public uint[] main { get; set; }
        public uint[] extra { get; set; }
    }

    public static int Main(string[] args)
    {
        string assets = args[0];
        string managed = args[1];
        AssemblyLoadContext.Default.Resolving += (_, requested) =>
        {
            foreach (string directory in new[] {managed, Path.Combine(managed, "UnityEngine")}) {
                string path = Path.Combine(directory, requested.Name + ".dll");
                if (File.Exists(path)) return AssemblyLoadContext.Default.LoadFromAssemblyPath(path);
            }
            return null;
        };
        return Run(assets, args[2], args[3]);
    }

    static int Run(string assets, string native, string fixtures)
    {
        NativeLibrary.SetDllImportResolver(typeof(DuelSession).Assembly, (name, _, __) =>
            name == "ygoengine" ? NativeLibrary.Load(native) : IntPtr.Zero);
        BackgroundCardDatabase.Load(assets);
        var options = new JsonSerializerOptions { IncludeFields = true };
        string resources = Path.Combine(Path.GetDirectoryName(assets), "Resources");
        T ReadPolicy<T>(string name) => JsonSerializer.Deserialize<T>(
            File.ReadAllText(Path.Combine(resources, name + ".json")), options);
        var policy = DuelAiPolicy.FromModel(ReadPolicy<DuelAiPolicy.Model>(DuelAiPolicy.ResourceName));
        var links = LinkComboPolicy.FromModel(ReadPolicy<LinkComboPolicy.PlannerModel>(LinkComboPolicy.ResourceName));
        if (policy == null || links == null)
            throw new InvalidDataException("Both included Master AI policies must load.");
        var decks = JsonSerializer.Deserialize<Deck[]>(File.ReadAllText(fixtures));
        int nativeErrors = 0;
        if (YgoNativeBridge.Initialize(assets, (kind, message) =>
        {
            if (kind != 0) return;
            nativeErrors++;
            Console.Error.WriteLine(message);
        }) != 0) return 4;
        try
        {
            for (int seed = 0; seed < 3; seed++)
            {
                foreach (bool first in new[] {true, false})
                {
                    using var duel = new DuelSession(recordPlanningReplay: true);
                    if (!duel.StartNewDuel(decks[0].main, decks[0].extra, decks[1].main, decks[1].extra,
                            p0GoesFirst: first, seed: new ulong[] {101UL + (uint)seed, 173, 211, 379})) return 5;
                    var pilots = new[] { TacticalAI.CreateMasterOpponent(policy, links),
                        TacticalAI.CreateMasterOpponent(policy, links) };
                    int steps = 0;
                    while (!duel.IsFinished && duel.ActivePrompt is { } prompt && steps++ < 2000)
                    {
                        byte[] answer = pilots[prompt.playerId].ComputeResponse(duel, prompt);
                        if (answer == null || answer.Length == 0) return 6;
                        duel.SubmitResponse(answer);
                        if (duel.RetryCount != 0) return 7;
                    }
                    string winner = duel.Winner is 0 or 1 ? decks[duel.Winner == duel.HumanPlayerIndex ? 0 : 1].name : "none";
                    Console.WriteLine(JsonSerializer.Serialize(new
                    {
                        seed, firstDeck = decks[first ? 0 : 1].name, finished = duel.IsFinished,
                        winner, winnerSeat = duel.Winner, turns = duel.TurnNumber,
                        steps, retries = duel.RetryCount, nativeErrors,
                        planningBranches = pilots[0].SimulatedComboBranches + pilots[1].SimulatedComboBranches
                    }));
                    if (!duel.IsFinished || nativeErrors != 0) return 8;
                }
            }
            return 0;
        }
        finally { YgoNativeBridge.Shutdown(); }
    }
}
