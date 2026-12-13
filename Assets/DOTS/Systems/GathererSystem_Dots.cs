using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

// Gatherer bots. Serving: park at a spot near a group of miners and stay there, so full miners know where to
// unload (WorkerBotSystem does the hand-over). It only moves on when no working miner is within reach of its
// spot, then parks near the closest group again. Hauling: once full, or when shot at, fly to the nearest
// drop-off, unload into the player's storage, then go back to the same spot.
// Orders: right-click an asteroid or a spot with a gatherer selected to park it there.
[BurstCompile]
[UpdateAfter(typeof(WorkerBotSystem_Dots))]
public partial struct GathererSystem_Dots : ISystem
{
    private const float HoverDistance = 12f; // how far from the miners' middle it waits

    public void OnCreate(ref SystemState state)
    {
        state.RequireForUpdate<Gatherer>();
        state.RequireForUpdate<BuildCatalog>();
    }

    [BurstCompile]
    public void OnUpdate(ref SystemState state)
    {
        state.CompleteDependency();
        BuildCatalog catalog = SystemAPI.GetSingleton<BuildCatalog>();
        if (SystemAPI.HasSingleton<GameRules>() && !SystemAPI.GetSingleton<GameRules>().Allows(UnitId.Gatherer))
            return;
        float dt = SystemAPI.Time.DeltaTime;
        float speed = catalog.botSpeed * (catalog.gathererSpeedFactor > 0f ? catalog.gathererSpeedFactor : 0.8f);

        Entity player = Entity.Null;
        foreach (var (input, entity) in SystemAPI.Query<RefRO<InputData_Dots>>().WithAll<CargoItem>().WithEntityAccess())
            player = entity;

        // Where the miners are working.
        var miners = new NativeList<float3>(Allocator.Temp);
        foreach (var (bot, transform) in SystemAPI.Query<RefRO<WorkerBot>, RefRO<LocalTransform>>().WithNone<Gatherer>())
            if (bot.ValueRO.state == BotState.Mining || bot.ValueRO.state == BotState.Returning)
                miners.Add(transform.ValueRO.Position);

        var gatherers = new NativeList<Entity>(Allocator.Temp);
        foreach (var (g, entity) in SystemAPI.Query<RefRO<Gatherer>>().WithEntityAccess())
            gatherers.Add(entity);

        for (int n = 0; n < gatherers.Length; n++)
        {
            Entity entity = gatherers[n];
            WorkerBot bot = SystemAPI.GetComponent<WorkerBot>(entity);
            Gatherer g = SystemAPI.GetComponent<Gatherer>(entity);
            LocalTransform t = SystemAPI.GetComponent<LocalTransform>(entity);
            DynamicBuffer<CargoItem> held = SystemAPI.GetBuffer<CargoItem>(entity);

            // Orders arrive as a miner's would: a spot (Moving) or an asteroid (Mining) becomes the new post.
            Entity dropOff = NearestDropOff(ref state, t.Position.xz);
            if (bot.state == BotState.Moving)
            {
                g.post = bot.destination;
                g.post.y = 0f;
                g.hasPost = true;
                g.ordered = true;
                bot.state = BotState.Idle;
            }
            else if (bot.state == BotState.Mining)
            {
                if (bot.target != Entity.Null && SystemAPI.HasComponent<LocalTransform>(bot.target))
                {
                    // Park just off the asteroid, on the home side.
                    float3 rock = SystemAPI.GetComponent<LocalTransform>(bot.target).Position;
                    float rockRadius = SystemAPI.HasComponent<AsteroidHex>(bot.target) ? SystemAPI.GetComponent<AsteroidHex>(bot.target).radius : 10f;
                    g.post = rock + HomeSide(ref state, rock, dropOff) * (rockRadius + HoverDistance);
                    g.post.y = 0f;
                    g.hasPost = true;
                    g.ordered = true;
                }
                bot.state = BotState.Idle;
            }
            else if (bot.state == BotState.Returning)
            {
                g.hauling = true;
                bot.state = BotState.Idle;
            }

            // Shot at: run home with whatever it has.
            if (SystemAPI.HasComponent<Health>(entity))
            {
                float health = SystemAPI.GetComponent<Health>(entity).current;
                if (bot.lastHealth > 0f && health < bot.lastHealth - 0.01f)
                    g.hauling = true;
                bot.lastHealth = health;
            }

            float total = Total(held);
            if (!g.hauling && total >= g.capacity * 0.95f)
                g.hauling = true;

            if (g.hauling)
            {
                if (dropOff == Entity.Null)
                    g.hauling = false;
                else
                {
                    float3 home = SystemAPI.GetComponent<LocalTransform>(dropOff).Position;
                    float homeRadius = SystemAPI.GetComponent<Building>(dropOff).radius;
                    float3 dock = home + math.normalizesafe(t.Position - home, new float3(0f, 0f, 1f)) * (homeRadius + 3f);
                    if (MoveTowards(ref t, dock, speed, catalog, dt, 2f))
                    {
                        Unload(ref state, held, player);
                        g.hauling = false;
                    }
                }
            }
            else
            {
                // Stay put while any working miner can still reach the spot. Only when none can (or there is no
                // spot yet) pick a new one: beside the group around the nearest miner, on the home side.
                bool minersNear = g.hasPost && AnyWithin(miners, g.post.xz, catalog.gathererReach);
                if (minersNear)
                    g.ordered = false; // from now on it moves on by itself when they leave
                bool needSpot = !g.hasPost || (!minersNear && !g.ordered);
                if (needSpot && NearestPoint(miners, t.Position.xz, out float3 nearest))
                {
                    Centroid(miners, nearest.xz, catalog.gathererReach * 0.5f, out float3 middle);
                    g.post = middle + HomeSide(ref state, middle, dropOff) * HoverDistance;
                    g.post.y = 0f;
                    g.hasPost = true;
                }
                if (g.hasPost)
                    MoveTowards(ref t, g.post, speed, catalog, dt, 2f);
            }

            SystemAPI.SetComponent(entity, bot);
            SystemAPI.SetComponent(entity, g);
            SystemAPI.SetComponent(entity, t);
        }

        miners.Dispose();
        gatherers.Dispose();
    }

    private void Unload(ref SystemState state, DynamicBuffer<CargoItem> held, Entity player)
    {
        if (player == Entity.Null)
            return;
        DynamicBuffer<CargoItem> playerCargo = SystemAPI.GetBuffer<CargoItem>(player);
        bool limited = SystemAPI.HasBuffer<StorageCapacity>(player);
        DynamicBuffer<StorageCapacity> limits = limited ? SystemAPI.GetBuffer<StorageCapacity>(player) : default;
        for (int i = 0; i < held.Length && i < playerCargo.Length; i++)
        {
            float room = limited && i < limits.Length ? math.max(0f, limits[i].value - playerCargo[i].amount) : float.MaxValue;
            float moved = math.min(held[i].amount, room);
            CargoItem item = playerCargo[i];
            item.amount += moved;
            playerCargo[i] = item;
            held[i] = new CargoItem { amount = held[i].amount - moved };
        }
    }

    private Entity NearestDropOff(ref SystemState state, float2 from)
    {
        Entity best = Entity.Null;
        float bestSqr = float.MaxValue;
        foreach (var (building, transform, entity) in
                 SystemAPI.Query<RefRO<Building>, RefRO<LocalTransform>>().WithEntityAccess())
        {
            BuildingId id = building.ValueRO.id;
            if ((id != BuildingId.WorkerFactory && id != BuildingId.Storage) || !building.ValueRO.IsComplete)
                continue;
            float dSqr = math.distancesq(transform.ValueRO.Position.xz, from);
            if (dSqr < bestSqr)
            {
                bestSqr = dSqr;
                best = entity;
            }
        }
        return best;
    }

    private float3 HomeSide(ref SystemState state, float3 from, Entity dropOff)
    {
        if (dropOff == Entity.Null)
            return new float3(0f, 0f, -1f);
        float3 d = SystemAPI.GetComponent<LocalTransform>(dropOff).Position - from;
        d.y = 0f;
        return math.normalizesafe(d, new float3(0f, 0f, -1f));
    }

    private static bool AnyWithin(NativeList<float3> points, float2 around, float radius)
    {
        float r2 = radius * radius;
        for (int i = 0; i < points.Length; i++)
            if (math.distancesq(points[i].xz, around) <= r2)
                return true;
        return false;
    }

    private static bool NearestPoint(NativeList<float3> points, float2 from, out float3 nearest)
    {
        nearest = default;
        float bestSqr = float.MaxValue;
        for (int i = 0; i < points.Length; i++)
        {
            float d = math.distancesq(points[i].xz, from);
            if (d < bestSqr)
            {
                bestSqr = d;
                nearest = points[i];
            }
        }
        return bestSqr < float.MaxValue;
    }

    private static bool Centroid(NativeList<float3> points, float2 around, float radius, out float3 middle)
    {
        middle = default;
        int count = 0;
        float r2 = radius * radius;
        for (int i = 0; i < points.Length; i++)
        {
            if (math.distancesq(points[i].xz, around) > r2)
                continue;
            middle += points[i];
            count++;
        }
        if (count == 0)
            return false;
        middle /= count;
        middle.y = 0f;
        return true;
    }

    private static float Total(DynamicBuffer<CargoItem> cargo)
    {
        float total = 0f;
        for (int i = 0; i < cargo.Length; i++)
            total += cargo[i].amount;
        return total;
    }

    private static bool MoveTowards(ref LocalTransform t, float3 target, float speed, in BuildCatalog catalog, float dt, float arriveDistance)
    {
        float3 delta = target - t.Position;
        delta.y = 0f;
        float distance = math.length(delta);
        if (distance <= arriveDistance)
            return true;
        float3 direction = delta / distance;
        float step = math.min(speed * dt, distance);
        t.Position += direction * step;
        t.Position.y = 0f;
        direction.y = 0f;
        quaternion goal = quaternion.LookRotationSafe(direction, math.up());
        float angle = math.angle(t.Rotation, goal);
        float maxStep = catalog.botTurnSpeed * dt;
        t.Rotation = angle <= maxStep ? goal : math.slerp(t.Rotation, goal, maxStep / angle);
        return distance - step <= arriveDistance;
    }
}
