using System.Collections.Generic;
using UnityEngine;
using KitchenRumble.Vfx;

namespace KitchenRumble.Pvp
{
    /// <summary>
    /// Turns authoritative game state into audio events on every peer.
    /// Hits, drops, throws, landings, cooking and plating are derived from the
    /// replicated state, so host and clients hear the same thing.
    /// </summary>
    public sealed partial class PvpGame
    {
        struct AudioFood
        {
            public Location location;
            public int holder, station;
            public bool cooked, falling, ovenDing;
            public Vector3 position;
            public double time;
            public float vy;
        }

        readonly Dictionary<int, AudioFood> audioFoodLog = new Dictionary<int, AudioFood>();
        readonly HashSet<int> audioSeenFoods = new HashSet<int>();
        readonly Dictionary<int, double> audioLandAt = new Dictionary<int, double>();
        readonly Dictionary<int, double> audioLandMute = new Dictionary<int, double>();
        readonly Dictionary<int, double> audioPopped = new Dictionary<int, double>();
        readonly int[] audioHits = { 0, 0, 0, 0 };
        readonly int[] audioHeld = { -1, -1, -1, -1 };
        readonly bool[,] audioPlate = new bool[4, 4];
        readonly int[] audioBurgers = new int[4];
        readonly bool[] audioStunned = new bool[4];
        readonly bool[] audioJustStunned = new bool[4];
        readonly long[] audioDash = new long[4];
        readonly long[] audioJump = new long[4];
        readonly long[] audioLand = new long[4];
        bool audioReady;
        int audioWinner = -1;

        PlayerState[] AudioPlayers
        {
            get
            {
                if (net == null) return null;
                if (net.IsServer) return session != null && session.Rules != null ? session.Rules.Players : null;
                return world != null ? world.players : null;
            }
        }

        double AudioNow => net != null && net.IsServer ? Time.timeAsDouble : world != null ? world.time : 0.0;

        void AudioBind()
        {
            audioReady = false;
            var players = AudioPlayers;
            if (players == null || players.Length < 4 || players[0] == null) return;
            double now = AudioNow;
            for (int i = 0; i < 4; i++)
            {
                audioHits[i] = players[i].hits;
                audioHeld[i] = players[i].held;
                for (int j = 0; j < 4; j++) audioPlate[i, j] = players[i].plate[j];
                audioStunned[i] = now < players[i].stunUntil;
                audioDash[i] = AudioDashSerial(i);
                audioJump[i] = AudioJumpSerial(i);
                audioLand[i] = AudioLandSerial(i);
            }
            audioFoodLog.Clear();
            audioLandAt.Clear();
            audioLandMute.Clear();
            audioPopped.Clear();
            if (net.IsServer)
            {
                foreach (var food in session.Rules.Foods.Values) AudioRememberFood(food, AudioServerPosition(food), now);
            }
            else if (world != null && world.foods != null)
            {
                foreach (var frame in world.foods) AudioRememberFood(frame.state, frame.position, now);
            }
            audioWinner = world != null ? world.winner : -1;
            audioReady = true;
        }

        void AudioRememberFood(FoodState food, Vector3 position, double now)
        {
            audioFoodLog[food.id] = new AudioFood
            {
                location = food.location,
                holder = food.holder,
                station = food.station,
                cooked = food.cooked,
                ovenDing = food.readyAt > 0 && now >= food.readyAt,
                position = position,
                time = now,
                vy = 0f,
                falling = false
            };
            audioPopped[food.id] = food.poppedAt;
        }

        Vector3 AudioServerPosition(FoodState food)
        {
            if (food.location == Location.Oven) return stations[0] + Vector3.up * .3f;
            if (food.location == Location.Pan) return stationSpots[1] + Vector3.up * .12f;
            if (food.location == Location.Torch) return foodPositions.TryGetValue(food.id, out var torchPos) ? torchPos : stations[2];
            if (food.location == Location.Sink) return foodPositions.TryGetValue(food.id, out var sinkPos) ? sinkPos : stations[3];
            if (food.location == Location.Hand && food.holder >= 0 && food.holder < 4 && motors[food.holder] != null)
                return motors[food.holder].transform.position + Vector3.up * .6f;
            if (foodPositions.TryGetValue(food.id, out var position)) return position;
            if (food.station >= 0 && food.station < 2) return stations[food.station] + Vector3.up * .3f;
            return stations[0];
        }

        long AudioDashSerial(int slot)
        {
            if (net != null && net.IsServer) return motors[slot] != null ? motors[slot].DashSerial : 0;
            return world != null && world.actors != null && slot < world.actors.Length ? world.actors[slot].dash : 0;
        }

        long AudioJumpSerial(int slot)
        {
            if (net != null && net.IsServer) return motors[slot] != null ? motors[slot].JumpSerial : 0;
            if (slot == local && motors[slot] != null) return motors[slot].JumpSerial;
            return world != null && world.actors != null && slot < world.actors.Length ? world.actors[slot].jump : 0;
        }

        long AudioLandSerial(int slot)
        {
            if (net != null && net.IsServer) return motors[slot] != null ? motors[slot].LandSerial : 0;
            if (slot == local && motors[slot] != null) return motors[slot].LandSerial;
            return world != null && world.actors != null && slot < world.actors.Length ? world.actors[slot].land : 0;
        }

        float AudioLandImpact(int slot)
        {
            if (net != null && net.IsServer) return motors[slot] != null ? motors[slot].LastLandImpact : 0f;
            if (slot == local && motors[slot] != null) return motors[slot].LastLandImpact;
            return world != null && world.actors != null && slot < world.actors.Length ? world.actors[slot].landImpact : 0f;
        }

        static string IngredientKey(Ingredient ingredient)
        {
            switch (ingredient)
            {
                case Ingredient.Bun: return "bun";
                case Ingredient.Patty: return "patty";
                case Ingredient.Cheese: return "cheese";
                default: return "tomato";
            }
        }

        static string KnifeHitGroup(Ingredient ingredient) => "knife_hit_" + IngredientKey(ingredient);
        static string PlayerLandGroup(Ingredient ingredient) => "player_land_" + IngredientKey(ingredient);

        Vector3 AudioMotorPosition(int slot)
        {
            return motors[slot] != null ? motors[slot].transform.position + Vector3.up * .45f : transform.position;
        }

        Vector3 AudioHitOrigin(int slot, Vector3 outward)
        {
            if (motors[slot] == null) return transform.position;
            var body = motors[slot].transform;
            var box = motors[slot].GetComponent<BoxCollider>();
            Vector3 center = body.position + Vector3.up * .3f;
            float radius = .3f;
            if (box != null)
            {
                center = body.TransformPoint(box.center);
                var scale = body.lossyScale;
                radius = Mathf.Max(box.size.x * Mathf.Abs(scale.x), box.size.z * Mathf.Abs(scale.z)) * .5f;
            }
            var flat = new Vector3(outward.x, 0f, outward.z);
            if (flat.sqrMagnitude < .0001f) flat = body.forward;
            return center + flat.normalized * Mathf.Min(.08f, radius * .25f);
        }

        Vector3 AudioFeetPosition(int slot)
        {
            return motors[slot] != null ? motors[slot].transform.position + Vector3.up * .08f : transform.position;
        }

        Vector3 AudioActorForward(int slot)
        {
            if (motors[slot] != null) return motors[slot].transform.forward;
            if (world != null && world.actors != null && slot >= 0 && slot < world.actors.Length)
                return world.actors[slot].rotation * Vector3.forward;
            return Vector3.forward;
        }

        // The host knows the attacker; clients approximate with the target facing.
        // Both keep an outward/up bias so debris never sprays into the body.
        Vector3 AudioHitDirection(int target, int attacker)
        {
            Vector3 dir = Vector3.zero;
            if (attacker >= 0 && attacker < 4 && motors[target] != null && motors[attacker] != null)
            {
                dir = motors[target].transform.position - motors[attacker].transform.position;
                dir.y = 0f;
            }
            if (dir.sqrMagnitude < .0001f) dir = AudioActorForward(target);
            dir.y = 0f;
            if (dir.sqrMagnitude < .0001f) dir = Vector3.forward;
            return (dir.normalized + Vector3.up * .32f).normalized;
        }

        // Called by KnifeTurn on the host so a blade hit is heard on the same frame.
        void AudioConsumeHits(int attacker)
        {
            if (!audioReady || net == null || !net.IsServer) return;
            var players = session.Rules.Players;
            if (players == null) return;
            for (int i = 0; i < 4; i++)
            {
                int hits = players[i].hits;
                if (hits > audioHits[i])
                {
                    KitchenAudio.PlayGroup(KnifeHitGroup(players[i].ingredient), AudioMotorPosition(i), .9f, .035f);
                    KitchenVfx.Hit(IngredientKey(players[i].ingredient), AudioHitOrigin(i, AudioHitDirection(i, attacker)), AudioHitDirection(i, attacker), false);
                }
                else if (hits < audioHits[i] && audioHits[i] > 0)
                {
                    // One finisher burst: same material, slightly larger, synced with the detached food pop.
                    KitchenAudio.PlayGroup(KnifeHitGroup(players[i].ingredient), AudioMotorPosition(i), .9f, .03f);
                    KitchenVfx.Hit(IngredientKey(players[i].ingredient), AudioHitOrigin(i, AudioHitDirection(i, attacker)), AudioHitDirection(i, attacker), true);
                }
                audioHits[i] = hits;
            }
        }

        void AudioTick()
        {
            if (!bound || !session.State.running) return;
            if (!audioReady)
            {
                if (AudioPlayers == null) return;
                AudioBind();
            }
            var players = AudioPlayers;
            if (players == null || players.Length < 4 || players[0] == null) return;

            double now = AudioNow;
            for (int i = 0; i < 4; i++)
            {
                bool stunned = now < players[i].stunUntil;
                audioJustStunned[i] = stunned && !audioStunned[i];
                audioStunned[i] = stunned;

                int hits = players[i].hits;
                if (hits > audioHits[i])
                {
                    KitchenAudio.PlayGroup(KnifeHitGroup(players[i].ingredient), AudioMotorPosition(i), .9f, .035f);
                    KitchenVfx.Hit(IngredientKey(players[i].ingredient), AudioHitOrigin(i, AudioHitDirection(i, -1)), AudioHitDirection(i, -1), false);
                }
                else if (hits < audioHits[i] && audioHits[i] > 0)
                {
                    KitchenAudio.PlayGroup(KnifeHitGroup(players[i].ingredient), AudioMotorPosition(i), .9f, .03f);
                    KitchenVfx.Hit(IngredientKey(players[i].ingredient), AudioHitOrigin(i, AudioHitDirection(i, -1)), AudioHitDirection(i, -1), true);
                }
                audioHits[i] = hits;

                int held = players[i].held;
                if (audioHeld[i] < 0 && held >= 0)
                {
                    KitchenAudio.PlayGroup("pickup", AudioMotorPosition(i), .9f, .035f);
                    KitchenVfx.Pickup(IngredientKey(players[i].ingredient), AudioMotorPosition(i) + Vector3.up * .05f);
                }
                audioHeld[i] = held;

                for (int layer = 0; layer < 4; layer++)
                {
                    bool lit = players[i].plate[layer];
                    if (lit && !audioPlate[i, layer])
                    {
                        if (i == local)
                        {
                            KitchenAudio.Play("plate_place", plates[i], .9f);
                            KitchenAudio.Play("layer_lit", plates[i], .82f);
                            KitchenVfx.Plate(IngredientKey((Ingredient)layer), plates[i] + Vector3.up * (.16f + layer * .12f));
                        }
                        else
                        {
                            KitchenAudio.Play("plate_place", plates[i], .3f);
                            KitchenAudio.Play("layer_lit", plates[i], .3f);
                        }
                    }
                    audioPlate[i, layer] = lit;
                }
                if (players[i].burgers > audioBurgers[i])
                {
                    audioBurgers[i] = players[i].burgers;
                    KitchenAudio.Play("plate_place", plates[i], i == local ? .9f : .3f);
                    KitchenAudio.Play("layer_lit", plates[i], i == local ? .82f : .3f);
                }
            }

            audioSeenFoods.Clear();
            if (net.IsServer)
            {
                foreach (var food in session.Rules.Foods.Values)
                    AudioConsumeFood(food, AudioServerPosition(food), now);
            }
            else if (world != null && world.foods != null)
            {
                foreach (var frame in world.foods)
                    AudioConsumeFood(frame.state, frame.position, now);
            }

            if (audioFoodLog.Count > 0)
            {
                var stale = new List<int>();
                foreach (var pair in audioFoodLog) if (!audioSeenFoods.Contains(pair.Key)) stale.Add(pair.Key);
                for (int i = 0; i < stale.Count; i++)
                {
                    audioFoodLog.Remove(stale[i]);
                    audioLandAt.Remove(stale[i]);
                    audioLandMute.Remove(stale[i]);
                    audioPopped.Remove(stale[i]);
                }
            }

            for (int i = 0; i < 4; i++)
            {
                long serial = AudioDashSerial(i);
                if (serial > audioDash[i])
                {
                    KitchenAudio.PlayGroup("dash_launch", AudioMotorPosition(i), .95f, .02f);
                    Vector3 dashDir = AudioActorForward(i);
                    KitchenVfx.Dash(AudioFeetPosition(i) + dashDir * .35f, dashDir);
                    audioDash[i] = serial;
                }

                long jump = AudioJumpSerial(i);
                if (jump > audioJump[i])
                {
                    KitchenAudio.PlayGroup("jump", AudioMotorPosition(i), .75f, .03f);
                    audioJump[i] = jump;
                }

                long land = AudioLandSerial(i);
                if (land > audioLand[i])
                {
                    float impact = AudioLandImpact(i);
                    float level = Mathf.Lerp(.42f, .78f, Mathf.InverseLerp(2.5f, 10f, impact));
                    KitchenAudio.PlayGroup(PlayerLandGroup(players[i].ingredient), AudioMotorPosition(i), level, .02f);
                    audioLand[i] = land;
                }
            }

            int winner = world != null ? world.winner : -1;
            if (winner >= 0 && audioWinner < 0)
            {
                audioWinner = winner;
                if (KitchenAudio.Instance != null) KitchenAudio.Instance.PlayResultSequence();
            }
            else if (winner < 0 && audioWinner >= 0)
            {
                audioWinner = -1;
            }

            UpdateCookingLoops(now, winner);

            if (local >= 0 && local < 4 && motors[local] != null && KitchenAudio.Instance != null)
            {
                bool charging = world != null && !world.over && world.winner < 0 && motors[local].IsCharging && !motors[local].IsDashing;
                if (charging) KitchenAudio.Instance.ChargeUpdate(motors[local].DashChargeProgress);
                else KitchenAudio.Instance.ChargeStop();
            }
        }

        void UpdateCookingLoops(double now, int winner)
        {
            bool pan = false, oven = false;
            Vector3 panPosition = stationSpots[1] + Vector3.up * .12f;
            Vector3 ovenPosition = stations[0] + Vector3.up * .28f;
            if (winner < 0 && (world == null || !world.over))
            {
                if (net.IsServer)
                {
                    foreach (var station in session.Rules.Stations.Values)
                    {
                        if (station.food < 0) continue;
                        if (!session.Rules.Foods.TryGetValue(station.food, out var food)) continue;
                        if (now >= food.readyAt) continue;
                        if (food.location == Location.Pan && food.ingredient == Ingredient.Patty)
                        {
                            pan = true;
                            panPosition = fryingPan != null ? fryingPan.position + Vector3.up * .14f : stationSpots[1] + Vector3.up * .12f;
                        }
                        else if (food.location == Location.Oven && food.ingredient == Ingredient.Bun)
                        {
                            oven = true;
                            ovenPosition = stations[0] + Vector3.up * .28f;
                        }
                    }
                }
                else if (world != null && world.foods != null)
                {
                    foreach (var frame in world.foods)
                    {
                        var food = frame.state;
                        if (food.station < 0 || now >= food.readyAt) continue;
                        if (food.location == Location.Pan && food.ingredient == Ingredient.Patty)
                        {
                            pan = true;
                            panPosition = fryingPan != null ? fryingPan.position + Vector3.up * .14f : stationSpots[1] + Vector3.up * .12f;
                        }
                        else if (food.location == Location.Oven && food.ingredient == Ingredient.Bun)
                        {
                            oven = true;
                            ovenPosition = stations[0] + Vector3.up * .28f;
                        }
                    }
                }
            }
            if (KitchenAudio.Instance != null) KitchenAudio.Instance.UpdateCooking(pan, oven, panPosition, ovenPosition);
            KitchenVfx.Cooking(pan, oven, panPosition, ovenPosition);
        }

        void AudioConsumeFood(FoodState food, Vector3 position, double now)
        {
            audioSeenFoods.Add(food.id);
            if (!audioFoodLog.TryGetValue(food.id, out var previous))
            {
                AudioRememberFood(food, position, now);
                return;
            }

            double dt = now - previous.time;
            if (dt <= 0.0 || dt > 2.0) dt = 1.0 / 20.0;
            float vy = (position.y - previous.position.y) / (float)dt;

            if (previous.holder >= 0 && food.holder < 0 && food.location == Location.Ground)
            {
                if (audioJustStunned[previous.holder] || audioStunned[previous.holder])
                {
                    KitchenAudio.PlayGroup("dash_knock", position, 1f, .02f);
                    KitchenVfx.DashKnock(IngredientKey(food.ingredient), AudioMotorPosition(previous.holder));
                }
                else
                {
                    KitchenVfx.Throw(IngredientKey(food.ingredient), AudioMotorPosition(previous.holder) + Vector3.up * .05f, AudioActorForward(previous.holder));
                }
                // Deliberate throws stay silent until the food contacts the floor; no airborne trail.
            }

            if (food.location != previous.location)
            {
                if (food.location == Location.Pan)
                {
                    KitchenAudio.PlayGroup("pan_place", stationSpots[1] + Vector3.up * .12f, .9f, .02f);
                    KitchenVfx.PanPlace(stationSpots[1] + Vector3.up * .12f);
                }
                if (previous.location == Location.Pan && food.location == Location.Ground && food.cooked)
                {
                    // Release puff at the pan only; the floor contact gets its own small effect later.
                    KitchenVfx.PanDone(stationSpots[1] + Vector3.up * .12f);
                    audioLandMute[food.id] = now + .55;
                }
                if (previous.location == Location.Oven && food.location == Location.Ground)
                    audioLandMute[food.id] = now + .7;
            }

            if (food.poppedAt > 0.0 && (!audioPopped.TryGetValue(food.id, out double popped) || popped != food.poppedAt))
            {
                KitchenAudio.Play("bun_pop", position, .95f);
                KitchenVfx.BunPop(position);
                audioPopped[food.id] = food.poppedAt;
                audioLandMute[food.id] = now + .5;
            }

            bool ovenDing = previous.ovenDing;
            if (!ovenDing && food.ingredient == Ingredient.Bun && food.readyAt > 0
                && (previous.location == Location.Oven || food.location == Location.Oven)
                && now >= food.readyAt)
            {
                KitchenAudio.Play("oven_done", stations[0], .82f);
                ovenDing = true;
            }
            bool falling = previous.falling || vy < -1.2f;
            if (food.location == Location.Ground && previous.location == Location.Ground)
            {
                bool wasFalling = previous.falling && previous.vy < -.8f;
                Vector3 panDelta = position - (fryingPan != null ? fryingPan.position : stationSpots[1]);
                bool insidePan = food.ingredient == Ingredient.Patty && food.cooked
                    && new Vector2(panDelta.x, panDelta.z).sqrMagnitude < .65f * .65f
                    && panDelta.y > -.10f && panDelta.y < .65f;
                bool muted = audioLandMute.TryGetValue(food.id, out double muteUntil) && now < muteUntil;
                bool cooled = audioLandAt.TryGetValue(food.id, out double landAt) && now - landAt < .18;
                if (wasFalling && vy > -.45f && !muted && !cooled && !insidePan
                    && Physics.Raycast(position + Vector3.up * .05f, Vector3.down, .28f, ~0, QueryTriggerInteraction.Ignore))
                {
                    KitchenAudio.PlayGroup("food_land_" + IngredientKey(food.ingredient), position, .78f, .025f);
                    KitchenVfx.Land(IngredientKey(food.ingredient), position);
                    audioLandAt[food.id] = now;
                    falling = false;
                }
            }

            audioFoodLog[food.id] = new AudioFood
            {
                location = food.location,
                holder = food.holder,
                station = food.station,
                cooked = food.cooked,
                ovenDing = ovenDing,
                position = position,
                time = now,
                vy = vy,
                falling = falling
            };
        }
    }
}