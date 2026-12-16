using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Loader;
using System.Text;
using System.Text.Json;
using YGOPortable.AI;
using YGOPortable.Core;

namespace YGOPortable.Editor
{
    internal static class BackgroundMatchDriver
    {
        private const BindingFlags PrivateStatic = BindingFlags.NonPublic | BindingFlags.Static;
        private static readonly JsonSerializerOptions JsonOptions = new() { IncludeFields = true };
        private static readonly MethodInfo Play = typeof(AiMatchBenchmark).GetMethod("PlayWithDevelopmentAudit", PrivateStatic);
        private static readonly MethodInfo Replay = typeof(AiMatchBenchmark).GetMethod("ReplayRecordedMatch", PrivateStatic);
        private static readonly MethodInfo Resume = typeof(AiMatchBenchmark).GetMethod("ResumeRecordedMatch", PrivateStatic);
        private static readonly FieldInfo NativeErrors = Play.ReturnType.GetField("nativeErrors");

        private sealed class MatchFixture
        {
            public int Id { get; set; }
            public int Seed { get; set; }
            public int Seat { get; set; }
            public string Era { get; set; }
            public string Rival { get; set; }
            public uint Method { get; set; }
            public PresetDeckInfo First { get; set; }
            public PresetDeckInfo Second { get; set; }
            public uint[] FirstTargets { get; set; }
            public uint[] SecondTargets { get; set; }
            public string RecordedMatch { get; set; }
            public int InspectStep { get; set; } = -1;
            public string AlternateResponse { get; set; }
            public bool ResumeAtInspection { get; set; }
            public bool MeasureLateDecisions { get; set; }
        }

        internal static DuelAiPolicy Policy { get; private set; }
        private static DuelAiPolicy _candidatePolicy;
        internal static LinkComboPolicy Links { get; private set; }
        private static BenchmarkPrevious.DuelAiPolicy _previousPolicy;
        private static BenchmarkPrevious.LinkComboPolicy _previousLinks;

        public static int Main(string[] args)
        {
            Console.OutputEncoding = Encoding.UTF8;
            string assets = args[0];
            string managed = args[1];
            AssemblyLoadContext.Default.Resolving += (_, requested) =>
            {
                foreach (string directory in new[] { managed, Path.Combine(managed, "UnityEngine") })
                {
                    string path = Path.Combine(directory, requested.Name + ".dll");
                    if (File.Exists(path)) return AssemblyLoadContext.Default.LoadFromAssemblyPath(path);
                }
                return null;
            };
            return Run(assets, args[2], args[3], args[4]);
        }

        private static int Run(string assets, string native, string fixtures, string previousResources)
        {
            NativeLibrary.SetDllImportResolver(typeof(DuelSession).Assembly, (name, _, __) =>
                name == "ygoengine" ? NativeLibrary.Load(native) : IntPtr.Zero);
            BackgroundCardDatabase.Load(assets);
            string resources = Path.Combine(Path.GetDirectoryName(assets), "Resources");
            Policy = DuelAiPolicy.FromModel(Read<DuelAiPolicy.Model>(resources, DuelAiPolicy.ResourceName));
            string candidatePath = Environment.GetEnvironmentVariable("YGO_BENCH_CANDIDATE_POLICY");
            _candidatePolicy = string.IsNullOrEmpty(candidatePath) ? Policy : DuelAiPolicy.FromModel(
                JsonSerializer.Deserialize<DuelAiPolicy.Model>(File.ReadAllBytes(candidatePath), JsonOptions));
            if (_candidatePolicy == null) throw new InvalidDataException("Invalid candidate policy.");
            Links = LinkComboPolicy.FromModel(Read<LinkComboPolicy.PlannerModel>(resources, LinkComboPolicy.ResourceName));
            _previousPolicy = BenchmarkPrevious.DuelAiPolicy.FromModel(
                Read<BenchmarkPrevious.DuelAiPolicy.Model>(previousResources, DuelAiPolicy.ResourceName));
            _previousLinks = BenchmarkPrevious.LinkComboPolicy.FromModel(
                Read<BenchmarkPrevious.LinkComboPolicy.PlannerModel>(previousResources, LinkComboPolicy.ResourceName));
            if (Policy == null || Links == null || _previousPolicy == null || _previousLinks == null)
                throw new InvalidDataException("One of the current or previous policy files did not load.");

            int nativeErrors = 0;
            if (YgoNativeBridge.Initialize(assets, (kind, message) =>
            {
                if (kind != 0) return;
                nativeErrors++;
                Console.Error.WriteLine(message);
            }) != 0) return 4;
            try
            {
                foreach (string line in File.ReadLines(fixtures))
                {
                    var fixture = JsonSerializer.Deserialize<MatchFixture>(line, JsonOptions);
                    int before = nativeErrors;
                    try
                    {
                        object match = fixture.RecordedMatch == null ? PlayMatch(fixture) :
                            ReplayMatch(fixture, () => nativeErrors);
                        NativeErrors.SetValue(match, nativeErrors - before);
                        Console.WriteLine(JsonSerializer.Serialize(match, JsonOptions));
                    }
                    catch (TargetInvocationException exception)
                    {
                        Console.Error.WriteLine(exception.InnerException ?? exception);
                        Console.WriteLine(JsonSerializer.Serialize(new
                        {
                            matchup = fixture.Id, seed = fixture.Seed, candidate = fixture.Seat,
                            error = (exception.InnerException ?? exception).Message,
                        }));
                    }
                }
                return 0;
            }
            finally { YgoNativeBridge.Shutdown(); }
        }

        private static object PlayMatch(MatchFixture fixture)
        {
            bool detached = Environment.GetEnvironmentVariable("YGO_BENCH_DETACHED_PLANNING") == "1";
            bool detachedPrevious = Environment.GetEnvironmentVariable("YGO_BENCH_DETACHED_PREVIOUS") == "1";
            var candidate = CurrentPilot(AIDifficulty.Master, detached, _candidatePolicy);
            var rival = RivalPilot(fixture.Rival, detachedPrevious);
            uint[][] developmentTargets = fixture.FirstTargets == null && fixture.SecondTargets == null
                ? null : new[] { fixture.FirstTargets, fixture.SecondTargets };
            return Play.Invoke(null, new object[]
            {
                fixture.Id, fixture.Seed, fixture.Seat, fixture.Era, fixture.Method,
                fixture.First, fixture.Second, fixture.Seat == 0 ? candidate : rival,
                fixture.Seat == 1 ? candidate : rival, false, true, developmentTargets,
            });
        }

        private static object ReplayMatch(MatchFixture fixture, Func<int> nativeErrors)
        {
            var original = JsonSerializer.Deserialize(File.ReadAllBytes(fixture.RecordedMatch), Play.ReturnType, JsonOptions);
            var decks = new Dictionary<int, PresetDeckInfo> { [fixture.First.id] = fixture.First, [fixture.Second.id] = fixture.Second };
            if (fixture.ResumeAtInspection)
            {
                var candidate = CurrentPilot(AIDifficulty.Master,
                    Environment.GetEnvironmentVariable("YGO_BENCH_DETACHED_PLANNING") == "1", _candidatePolicy);
                var rival = RivalPilot(fixture.Rival, Environment.GetEnvironmentVariable("YGO_BENCH_DETACHED_PREVIOUS") == "1");
                return Resume.Invoke(null, new object[] { original, fixture.InspectStep, fixture.AlternateResponse,
                    decks, nativeErrors, fixture.Seat, candidate, rival });
            }
            if (fixture.MeasureLateDecisions)
                AiMatchBenchmark.ReplayProbe = () => CurrentPilot(AIDifficulty.Master, true, _candidatePolicy);
            try
            {
                return Replay.Invoke(null, new object[] { original, fixture.InspectStep, fixture.AlternateResponse, false, decks, nativeErrors });
            }
            finally { AiMatchBenchmark.ReplayProbe = null; }
        }

        internal static string ToJson(object value) => JsonSerializer.Serialize(value, JsonOptions);
        internal static T FromJson<T>(string value) => JsonSerializer.Deserialize<T>(value, JsonOptions);

        private static AiMatchBenchmark.Pilot RivalPilot(string rival, bool detached)
        {
            if (rival == "included") return CurrentPilot(AIDifficulty.Master, detached, Policy);
            if (rival == "previous")
            {
                var ai = BenchmarkPrevious.TacticalAI.CreateMasterOpponent(_previousPolicy, _previousLinks);
                if (detached)
                {
#if YGO_BENCH_DETACHED_PREVIOUS
                    return PreviousDetachedPilot(ai);
#else
                    throw new InvalidOperationException("The benchmark was not built with previous-revision detached planning.");
#endif
                }
                return AiMatchBenchmark.TimedPilot(ai.ComputeResponse, ai.AdvanceComboPlanning,
                    () => ai.SimulatedComboBranches, () => ai.ChosenComboAlternatives);
            }
            if (detached)
                throw new InvalidOperationException("Detached rival planning requires a previous-revision fixture.");
            return CurrentPilot(Enum.Parse<AIDifficulty>(rival, ignoreCase: true));
        }

#if YGO_BENCH_DETACHED_PREVIOUS
        private static AiMatchBenchmark.Pilot PreviousDetachedPilot(BenchmarkPrevious.TacticalAI ai)
        {
            BenchmarkPrevious.DetachedAiPlanning pending = null;
            int requested = 0, accepted = 0;
            return AiMatchBenchmark.TimedPilot((duel, prompt) => ai.UsesDetachedPlanning(prompt)
                    ? ai.ComputeWithoutSpeculation(duel, prompt) : ai.ComputeResponse(duel, prompt),
                (duel, prompt) =>
                {
                    if (!ai.UsesDetachedPlanning(prompt)) return ai.AdvanceComboPlanning(duel, prompt);
                    if (pending == null)
                    {
                        pending = new BenchmarkPrevious.DetachedAiPlanning(ai, duel, prompt);
                        requested++;
                    }
                    if (!pending.TryTake(prompt, out var prepared, out string error)) return false;
                    pending = null;
                    if (error != null) throw new InvalidOperationException(error);
                    if (prepared != null)
                    {
                        ai = prepared;
                        accepted++;
                    }
                    return true;
                }, () => ai.SimulatedComboBranches, () => ai.ChosenComboAlternatives, () => (requested, accepted));
        }
#endif

        private static AiMatchBenchmark.Pilot CurrentPilot(AIDifficulty difficulty, bool detached = false, DuelAiPolicy policy = null)
        {
            var ai = difficulty == AIDifficulty.Master ? TacticalAI.CreateMasterOpponent(policy ?? Policy, Links) :
                new TacticalAI(policy ?? Policy, Links) { Difficulty = difficulty };
            if (detached) return AiMatchBenchmark.DetachedMasterPilot(ai);
            return AiMatchBenchmark.TimedPilot(ai.ComputeResponse, ai.AdvanceComboPlanning,
                () => ai.SimulatedComboBranches, () => ai.ChosenComboAlternatives);
        }

        private static T Read<T>(string directory, string name) =>
            JsonSerializer.Deserialize<T>(File.ReadAllBytes(Path.Combine(directory, name + ".json")), JsonOptions);

    }

    // The standalone compiler binds only benchmark messages to the terminal log.
    internal static class BackgroundLog
    {
        public static void Log(object message) => Console.Error.WriteLine(message);
        public static void LogWarning(object message) => Console.Error.WriteLine(message);
        public static void LogException(Exception error) => Console.Error.WriteLine(error);
    }
}
