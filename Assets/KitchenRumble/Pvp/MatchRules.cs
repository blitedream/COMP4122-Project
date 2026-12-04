using System;
using System.Collections.Generic;
namespace KitchenRumble.Pvp
{
    public enum Ingredient { Bun, Patty, Cheese, Tomato }
    public enum Location { Ground, Hand, Oven, Pan, Torch, Sink }
    public enum KitchenEventKind { None, Flood, PanFire, HauntedBin, LowGravity, Ice }

    [Serializable] public struct KitchenEventState
    {
        public KitchenEventKind kind;
        public int ordinal;
        public double endsAt;
    }
    [Serializable] public sealed class RulesConfig
    {
        public const float DefaultProcessingSeconds = 10f;
        public int hitsToDrop = 20;
        public float ovenSeconds = DefaultProcessingSeconds, panSeconds = DefaultProcessingSeconds,
            torchSeconds = DefaultProcessingSeconds, sinkSeconds = DefaultProcessingSeconds;
    }
    [Serializable] public sealed class PlayerState
    {
        public int id, held = -1, burgers;
        public double hits, hitDecayFrom;
        public int weaponHits, foodDrops;
        public Ingredient ingredient;
        public bool[] plate = new bool[4];
        public double stunUntil, respawnAt;
        public float knockYaw;
        public int carry = -1, carriedBy = -1;

        // The host and every HUD evaluate the same line from the replicated sample.
        public double HitsAt(double now)
        {
            double decaySeconds = Math.Max(0, now - hitDecayFrom);
            return Math.Max(0, hits - decaySeconds * MatchRules.HitDecayPerSecond);
        }
    }
    [Serializable] public sealed class FoodState
    {
        public int id, source, holder = -1, station = -1;
        public Ingredient ingredient;
        public bool cooked, charred;
        public Location location;
        public double cookingStartedAt;
        public double readyAt;
        public double poppedAt;

        public float PanProgress(double now)
        {
            if (cooked) return 1f;
            if (location != Location.Pan) return 0f;
            double duration = readyAt - cookingStartedAt;
            return duration <= 0 ? 1f : (float)Math.Max(0, Math.Min(1, (now - cookingStartedAt) / duration));
        }
    }
    [Serializable] public sealed class StationState
    {
        public int id, food = -1;
        public Ingredient accepts;
    }
    // Transport-independent authoritative state. Only the host mutates this instance.
    // Spatial reach, knife contact and input ownership must be validated by the Unity adapter.
    public sealed class MatchRules
    {
        public readonly PlayerState[] Players = new PlayerState[4];
        public readonly Dictionary<int, FoodState> Foods = new Dictionary<int, FoodState>();
        public readonly Dictionary<int, StationState> Stations = new Dictionary<int, StationState>();
        readonly RulesConfig config;
        readonly long[] lastTurn = { -1, -1, -1, -1 };
        readonly long[] lastDash = { -1, -1, -1, -1 };
        readonly HashSet<int>[] dashVictims = { new HashSet<int>(), new HashSet<int>(), new HashSet<int>(), new HashSet<int>() };
        readonly bool[] competitors = { true, true, true, true };
        int nextFood;
        public const double RoundSeconds = 300;
        public const int EventDuration = 30;
        public const int RespawnSeconds = 5;
        public const double HitTimeoutSeconds = 5;
        public const double HitDecayPerSecond = 3;
        public int HitsToDrop => config.hitsToDrop;
        const int EventCount = 4;
        public const int WarningSeconds = 15;

        // The public clock reveals when to warn. The host's draw stays private until the event begins.
        public static double WarningRemaining(double roundEnds, double now)
        {
            if (roundEnds <= 0) return 0;
            double elapsed = now - (roundEnds - RoundSeconds);
            for (int i = 1; i <= EventCount; i++)
            {
                double left = i * 60 - elapsed;
                if (left > 0 && left <= WarningSeconds) return left;
            }
            return 0;
        }
        readonly KitchenEventKind[] eventPool = { KitchenEventKind.Flood, KitchenEventKind.PanFire,
            KitchenEventKind.HauntedBin, KitchenEventKind.LowGravity, KitchenEventKind.Ice };
        public KitchenEventState CurrentEvent { get; private set; }
        public int Winner { get; private set; } = -1;
        public bool MatchOver { get; private set; }
        public bool Started { get; private set; }
        public double RoundEnds => double.IsNaN(clockStart) ? 0 : clockStart + RoundSeconds;
        double clockStart = double.NaN;
        double lastTickTime;
        bool iceWashDelayApplied;
        public MatchRules(RulesConfig settings, Random eventRandom = null)
        {
            if (settings == null || settings.hitsToDrop < 1 || settings.ovenSeconds < 0 || settings.panSeconds < 0 || settings.torchSeconds < 0 || settings.sinkSeconds < 0 || float.IsNaN(settings.ovenSeconds) || float.IsNaN(settings.panSeconds) || float.IsNaN(settings.torchSeconds) || float.IsNaN(settings.sinkSeconds) || float.IsInfinity(settings.ovenSeconds) || float.IsInfinity(settings.panSeconds) || float.IsInfinity(settings.torchSeconds) || float.IsInfinity(settings.sinkSeconds)) throw new ArgumentException("Invalid rule configuration");
            float torch = settings.torchSeconds > 0f ? settings.torchSeconds : RulesConfig.DefaultProcessingSeconds;
            float sink = settings.sinkSeconds > 0f ? settings.sinkSeconds : RulesConfig.DefaultProcessingSeconds;
            config = new RulesConfig { hitsToDrop = settings.hitsToDrop, ovenSeconds = settings.ovenSeconds, panSeconds = settings.panSeconds, torchSeconds = torch, sinkSeconds = sink };
            for (int i = 0; i < 4; i++) Players[i] = new PlayerState { id = i, ingredient = (Ingredient)i };
            // Only the host draws the event slots. Seats, frame rate and network retries never reroll them.
            var random = eventRandom ?? new Random(Guid.NewGuid().GetHashCode());
            for (int i = 0; i < EventCount; i++)
            {
                int pick = random.Next(i, eventPool.Length);
                var selected = eventPool[pick];
                eventPool[pick] = eventPool[i];
                eventPool[i] = selected;
            }
        }
        bool Active(int player) => Started && !MatchOver && player >= 0 && player < 4 && Players[player].respawnAt == 0;
        public void Start(bool[] participants = null)
        {
            if (Started || MatchOver) return;
            if (participants != null)
            {
                if (participants.Length != competitors.Length || Array.IndexOf(participants, true) < 0)
                    throw new ArgumentException("A match needs four role slots and at least one competitor.", nameof(participants));
                Array.Copy(participants, competitors, competitors.Length);
            }
            Started = true;
        }
        public void Tick(double now)
        {
            if (!Started || MatchOver || double.IsNaN(now) || double.IsInfinity(now)) return;
            if (double.IsNaN(clockStart)) clockStart = now;
            lastTickTime = now;
            foreach (var player in Players)
            {
                if (player.hits <= 0 || now <= player.hitDecayFrom) continue;
                player.hits = player.HitsAt(now);
                player.hitDecayFrom = now;
            }
            ApplySinkFreeze(now);
            CurrentEvent = EventAt(now);
            if (now >= clockStart + RoundSeconds) Finish();
        }
        KitchenEventState EventAt(double now)
        {
            double elapsed = now - clockStart;
            if (elapsed < 60 || elapsed >= 60 * (EventCount + 1)) return default;
            int ordinal = (int)(elapsed / 60);
            double endsAt = clockStart + ordinal * 60 + EventDuration;
            if (now >= endsAt) return default;
            return new KitchenEventState { kind = eventPool[ordinal - 1], ordinal = ordinal, endsAt = endsAt };
        }
        void Finish()
        {
            MatchOver = true;
            int best = 0, bestCount = -1;
            bool tie = false;
            for (int i = 0; i < 4; i++)
            {
                if (!competitors[i]) continue;
                int n = Players[i].burgers;
                if (n > bestCount) { bestCount = n; best = i; tie = false; }
                else if (n == bestCount) tie = true;
            }
            Winner = tie ? -1 : best;
        }
        public bool CanAttack(int player) => Active(player) && Players[player].held < 0 && Players[player].carry < 0;
        public bool IsStunned(int player, double now) => player >= 0 && player < 4 && !double.IsNaN(now) && !double.IsInfinity(now) && now < Players[player].stunUntil;
        public bool HasOutstanding(int source)
        { foreach (var food in Foods.Values) if (food.source == source) return true; return false; }
        public void AddStation(int id, Ingredient accepts)
        {
            if (accepts != Ingredient.Bun && accepts != Ingredient.Patty && accepts != Ingredient.Cheese && accepts != Ingredient.Tomato) throw new ArgumentException("Only oven, pan, torch or sink");
            Stations.Add(id, new StationState { id = id, accepts = accepts });
        }
        public List<int> CompleteKnifeTurn(int attacker, long turn, IEnumerable<int> contacts, double? now = null)
        {
            var spawned = new List<int>();
            if (!CanAttack(attacker) || turn <= lastTurn[attacker]) return spawned;
            lastTurn[attacker] = turn;
            var unique = new HashSet<int>(contacts);
            foreach (int target in unique)
            {
                int food = RegisterWeaponHit(attacker, target, now);
                if (food >= 0) spawned.Add(food);
            }
            return spawned;
        }
        public int RegisterWeaponHit(int attacker, int target, double? now = null)
        {
            if (!Active(attacker) || !Active(target) || attacker == target) return -1;
            double hitTime = now ?? lastTickTime;
            if (double.IsNaN(hitTime) || double.IsInfinity(hitTime)) return -1;
            var player = Players[target];
            player.hits = player.HitsAt(hitTime) + 1;
            player.hitDecayFrom = hitTime + HitTimeoutSeconds;
            player.weaponHits++;
            if (player.hits < config.hitsToDrop) return -1;
            player.hits = 0;
            player.foodDrops++;
            var food = new FoodState { id = nextFood++, source = target, ingredient = player.ingredient, location = Location.Ground };
            Foods.Add(food.id, food);
            return food.id;
        }
        public bool LiftPlayer(int player, int target, double now)
        {
            if (!CanAttack(player) || IsStunned(player, now) || target < 0 || target >= 4 || target == player) return false;
            if (!Active(target) || !IsStunned(target, now) || Players[target].carriedBy >= 0) return false;
            Players[player].carry = target;
            Players[target].carriedBy = player;
            return true;
        }
        public int ThrowCarried(int player)
        {
            if (!Active(player) || Players[player].carry < 0) return -1;
            int target = Players[player].carry;
            Players[player].carry = -1;
            if (target >= 0 && target < 4 && Players[target].carriedBy == player) Players[target].carriedBy = -1;
            return target;
        }
        public int DropHeld(int player)
        {
            if (!Active(player) || Players[player].held < 0) return -1;
            int id = Players[player].held;
            if (!Foods.TryGetValue(id, out var food) || food.location != Location.Hand) return -1;
            Players[player].held = -1;
            food.holder = -1;
            food.location = Location.Ground;
            return id;
        }
        public bool Pickup(int player, int foodId)
        {
            if (!CanAttack(player) || !Foods.TryGetValue(foodId, out var f) || f.location != Location.Ground) return false;
            Players[player].held = foodId; f.holder = player; f.location = Location.Hand; return true;
        }
        public bool PutOnStation(int player, int stationId, double now)
        {
            if (!Active(player) || double.IsNaN(now) || double.IsInfinity(now) || !Stations.TryGetValue(stationId, out var station) || station.food >= 0 || !Foods.TryGetValue(Players[player].held, out var f) || f.cooked || f.ingredient != station.accepts) return false;
            if (f.charred || (station.accepts == Ingredient.Patty && CurrentEvent.kind == KitchenEventKind.PanFire)) return false;
            if (station.accepts == Ingredient.Tomato && SinkFrozenAt(now)) return false;
            Players[player].held = -1; f.holder = -1; f.station = stationId;
            if (f.ingredient == Ingredient.Bun) { f.location = Location.Oven; f.readyAt = now + config.ovenSeconds; }
            else if (f.ingredient == Ingredient.Patty) { f.location = Location.Pan; f.cookingStartedAt = now; f.readyAt = now + config.panSeconds; }
            else if (f.ingredient == Ingredient.Cheese) { f.location = Location.Torch; f.readyAt = now + config.torchSeconds; }
            else { f.location = Location.Sink; f.cookingStartedAt = now; f.readyAt = now + config.sinkSeconds; }
            station.food = f.id; return true;
        }
        public int ReleaseFinishedPan(double now) => CurrentEvent.kind == KitchenEventKind.PanFire ? -1 : ReleaseFinished(now, Ingredient.Patty);
        public int ScorchPanContents()
        {
            if (CurrentEvent.kind != KitchenEventKind.PanFire) return -1;
            foreach (var station in Stations.Values)
            {
                if (station.accepts != Ingredient.Patty || !Foods.TryGetValue(station.food, out var food)) continue;
                station.food = -1;
                food.station = -1;
                food.charred = true;
                food.cooked = false;
                food.readyAt = 0;
                food.location = Location.Ground;
                return food.id;
            }
            return -1;
        }
        public int ReleaseFinishedOven(double now) => ReleaseFinished(now, Ingredient.Bun);
        public int ReleaseFinishedTorch(double now) => ReleaseFinished(now, Ingredient.Cheese);
        bool SinkFrozenAt(double now) => !double.IsNaN(clockStart) && EventAt(now).kind == KitchenEventKind.Ice;
        void ApplySinkFreeze(double now)
        {
            if (iceWashDelayApplied || double.IsNaN(clockStart)) return;
            // The schedule contains at most one ice event. Only reveal the delay once it starts.
            for (int i = 0; i < EventCount; i++)
            {
                if (eventPool[i] != KitchenEventKind.Ice) continue;
                double start = clockStart + (i+1)*60;
                if (now < start) return;
                iceWashDelayApplied = true;
                foreach (var station in Stations.Values)
                    if (station.accepts == Ingredient.Tomato && Foods.TryGetValue(station.food, out var food) &&
                        food.cookingStartedAt < start && food.readyAt > start) food.readyAt += EventDuration;
                return;
            }
        }
        public int ReleaseFinishedSink(double now)
        {
            if (double.IsNaN(now) || double.IsInfinity(now)) return -1;
            ApplySinkFreeze(now);
            return SinkFrozenAt(now) ? -1 : ReleaseFinished(now, Ingredient.Tomato);
        }
        int ReleaseFinished(double now, Ingredient kind)
        {
            if (!Started || MatchOver || double.IsNaN(now) || double.IsInfinity(now)) return -1;
            foreach (var station in Stations.Values)
            {
                if (station.accepts != kind || station.food < 0) continue;
                if (!Foods.TryGetValue(station.food, out var food) || now < food.readyAt) continue;
                station.food = -1;
                food.station = -1;
                food.holder = -1;
                food.cooked = true;
                food.location = Location.Ground;
                return food.id;
            }
            return -1;
        }
        public bool TakeFromStation(int player, int stationId, double now)
        {
            if (!CanAttack(player) || double.IsNaN(now) || double.IsInfinity(now) || !Stations.TryGetValue(stationId, out var station) || !Foods.TryGetValue(station.food, out var f) || now < f.readyAt) return false;
            if (station.accepts == Ingredient.Patty && CurrentEvent.kind == KitchenEventKind.PanFire) return false;
            if (station.accepts == Ingredient.Tomato)
            {
                ApplySinkFreeze(now);
                if (SinkFrozenAt(now) || now < f.readyAt) return false;
            }
            station.food = -1; f.station = -1; f.cooked = true; f.location = Location.Hand; f.holder = player; Players[player].held = f.id; return true;
        }
        public bool PutOnPlate(int player, int plateOwner)
        {
            if (!Active(player) || player != plateOwner || !Foods.TryGetValue(Players[player].held, out var f)) return false;
            int kind = (int)f.ingredient;
            if (Players[player].plate[kind] || f.charred || !f.cooked) return false;
            Players[player].plate[kind] = true; Players[player].held = -1; Foods.Remove(f.id);
            bool complete = true; foreach (bool layer in Players[player].plate) complete &= layer;
            if (complete) { Players[player].burgers++; for (int i = 0; i < 4; i++) Players[player].plate[i] = false; }
            return true;
        }
        public int DashContact(int attacker, int target, long dash, double now = double.NaN, float knockYaw = 0f)
        {
            if (!CanAttack(attacker) || target < 0 || target >= 4 || target == attacker || !Active(target) || dash < lastDash[attacker]) return -1;
            bool timed = !double.IsNaN(now) && !double.IsInfinity(now);
            if (timed && now < Players[target].stunUntil) return -1;
            if (dash > lastDash[attacker]) { lastDash[attacker] = dash; dashVictims[attacker].Clear(); }
            if (!dashVictims[attacker].Add(target)) return -1;
            if (timed) { Players[target].stunUntil = now + 5; Players[target].knockYaw = knockYaw; }
            int id = Players[target].held;
            if (id < 0) return -1;
            Players[target].held = -1; Foods[id].holder = -1; Foods[id].location = Location.Ground; return id;
        }
        public bool LoseFood(int foodId)
        {
            if (MatchOver || !Foods.TryGetValue(foodId, out var f)) return false;
            if (f.holder >= 0) Players[f.holder].held = -1;
            if (f.station >= 0) Stations[f.station].food = -1;
            return Foods.Remove(foodId);
        }
        public bool BinPlayer(int player, double now)
        {
            if (!Active(player) || double.IsNaN(now) || double.IsInfinity(now)) return false;
            FallOut(player);
            Players[player].hits = 0;
            Players[player].respawnAt = now + RespawnSeconds;
            return true;
        }
        public bool ReturnFromBin(int player, double now)
        {
            if (!Started || MatchOver || player < 0 || player >= Players.Length) return false;
            var state = Players[player];
            if (state.respawnAt == 0 || !(now >= state.respawnAt)) return false;
            state.respawnAt = 0;
            return true;
        }
        public void FallOut(int player)
        {
            if (!Active(player)) return;
            if (Players[player].held >= 0) LoseFood(Players[player].held);
            if (Players[player].carry >= 0) ThrowCarried(player);
            if (Players[player].carriedBy >= 0)
            {
                int holder = Players[player].carriedBy;
                Players[player].carriedBy = -1;
                if (holder >= 0 && holder < 4 && Players[holder].carry == player) Players[holder].carry = -1;
            }
            Players[player].stunUntil = 0;
        }
    }
}
