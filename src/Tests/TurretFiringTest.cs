using Spacevors.Domain;
using Spacevors.Domain.Components;
using Spacevors.Domain.Stats;
using Spacevors.Domain.Systems;
using Xunit;

namespace Tests;

public class TurretFiringTest
{
    [Fact]
    public void TestTurretCreatesAmmo()
    {
        var em = new EntityManager();

        // Create player with velocity
        var playerEntity = em.CreateEntity();
        em.AddComponent(playerEntity, new Position(new Vector2(100f, 100f)));
        em.AddComponent(playerEntity, new Velocity(new Vector2(10f, 5f)));
        em.AddComponent(playerEntity, new Player(Thrust: 100f, SideThrust: 80f, BackThrust: 40f, Boost: 2.5f, MaxHealth: 10, Radius: 18f, Xp: 0, Level: 1, PickupRadius: 60f, RotationSpeed: 5f));

        // Create turret
        var turretEntity = em.CreateEntity();
        em.AddComponent(turretEntity, new Position(new Vector2(0f, 0f)));
        em.AddComponent(turretEntity, new Rotation(0f));
        em.AddComponent(turretEntity, new Turret(
            Weapon: new WeaponStats(FireRate: 5f, AmmoSpeed: 500f, KickbackForce: 10f, PelletCount: 1, Scatter: 0.05f, ShotLifetime: 2f, Damage: 1),
            WeaponName: "TestWeapon",
            ArcAngle: MathF.PI / 4f,
            Range: 300f,
            AutoTarget: true));

        // Create an asteroid target (in front of turret - turret points DOWN with rotation 0)
        var asteroidEntity = em.CreateEntity();
        em.AddComponent(asteroidEntity, new Position(new Vector2(0f, -100f)));
        em.AddComponent(asteroidEntity, new Velocity(Vector2.Zero));
        em.AddComponent(asteroidEntity, new Asteroid(IsSmall: false, Radius: 30f));
        em.AddComponent(playerEntity, new PrimaryTarget(asteroidEntity));

        // Create view and run system
        var view = new WorldView(em);
        
        // Check cooldown before running
        var cooldown = CooldownHelper.GetCooldown(view, turretEntity);
        Assert.True(cooldown <= 0f, $"Turret has cooldown {cooldown}, expected <= 0");

        // Run TurretFiringSystem
        var commands = new CommandBuffer();
        var system = new TurretFiringSystem();
        system.Update(view, 1f / 60f, commands);

        Assert.True(commands.Commands.Count() > 0, $"No commands added! Cooldown={cooldown}");

        // Apply commands
        commands.Apply(em);

        // Check if ammo was created
        var ammoCount = em.GetEntitiesWithComponents<Ammo>().Count();
        Assert.True(ammoCount > 0, $"Expected ammo to be created, but got {ammoCount}");
    }

    [Fact]
    public void TestKickbackScalesWithShipRadius()
    {
        // Lightest ship (radius 46) gets 2/3 of base kickback; double the radius means 8x the mass.
        float light = KickbackAfterShot(radius: 46f);
        float heavy = KickbackAfterShot(radius: 92f);

        Assert.Equal(20f, light, precision: 5); // 30 * 2/3
        Assert.Equal(2.5f, heavy, precision: 5); // 30 * 2/3 / 8
    }

    private static float KickbackAfterShot(float radius)
    {
        var em = new EntityManager();

        var playerEntity = em.CreateEntity();
        em.AddComponent(playerEntity, new Position(new Vector2(100f, 100f)));
        em.AddComponent(playerEntity, new Velocity(Vector2.Zero));
        em.AddComponent(playerEntity, new Player(Thrust: 100f, SideThrust: 80f, BackThrust: 40f, Boost: 2.5f, MaxHealth: 10, Radius: radius, Xp: 0, Level: 1, PickupRadius: 60f, RotationSpeed: 5f));

        var turretEntity = em.CreateEntity();
        em.AddComponent(turretEntity, new Position(Vector2.Zero));
        em.AddComponent(turretEntity, new Rotation(0f));
        em.AddComponent(turretEntity, new Turret(
            Weapon: new WeaponStats(FireRate: 5f, AmmoSpeed: 500f, KickbackForce: 30f, PelletCount: 1, Scatter: 0.05f),
            WeaponName: "TestWeapon",
            ArcAngle: MathF.PI / 4f,
            Range: 300f));

        var asteroidEntity = em.CreateEntity();
        em.AddComponent(asteroidEntity, new Position(new Vector2(0f, -100f)));
        em.AddComponent(asteroidEntity, new Velocity(Vector2.Zero));
        em.AddComponent(asteroidEntity, new Asteroid(IsSmall: false, Radius: 30f));
        em.AddComponent(playerEntity, new PrimaryTarget(asteroidEntity));

        var commands = new CommandBuffer();
        new TurretFiringSystem().Update(new WorldView(em), 1f / 60f, commands);
        commands.Apply(em);

        // Shot goes down (-Y), so kickback pushes the player up (+Y).
        return em.GetComponent<Velocity>(playerEntity).Value.Y;
    }

    [Fact]
    public void SimultaneousTurretKickbacksAccumulate()
    {
        var em = new EntityManager();
        var player = em.CreateEntity();
        em.AddComponent(player, new Position(Vector2.Zero));
        em.AddComponent(player, new Velocity(Vector2.Zero));
        em.AddComponent(player, new Rotation(0f));
        em.AddComponent(player, new Player(Thrust: 100f, SideThrust: 80f, BackThrust: 40f, Boost: 2.5f, MaxHealth: 10, Radius: 46f));

        var asteroid = em.CreateEntity();
        em.AddComponent(asteroid, new Position(new Vector2(0f, -100f)));
        em.AddComponent(asteroid, new Velocity(Vector2.Zero));
        em.AddComponent(asteroid, new Asteroid(IsSmall: false, Radius: 30f));
        em.AddComponent(player, new PrimaryTarget(asteroid));

        var weapon = new WeaponStats(FireRate: 5f, AmmoSpeed: 500f, KickbackForce: 30f, PelletCount: 1, Scatter: 0f, ShotLifetime: 2f);
        for (int i = 0; i < 2; i++)
        {
            var turret = em.CreateEntity();
            em.AddComponent(turret, new Position(Vector2.Zero));
            em.AddComponent(turret, new Rotation(0f));
            em.AddComponent(turret, new Turret(weapon, "TestWeapon", Range: 300f));
        }

        var commands = new CommandBuffer();
        new TurretFiringSystem().Update(new WorldView(em), 1f / 60f, commands);
        commands.Apply(em);

        // Each shot contributes 30 * 2/3 = 20 px/s upward at the lightest hull radius.
        Assert.Equal(40f, em.GetComponent<Velocity>(player).Value.Y, precision: 3);
    }

    [Theory]
    [InlineData("MachineGun", TurretSlotName.MainGun, 0f, -100f, true)]   // straight ahead: inside the main gun's arc
    [InlineData("MachineGun", TurretSlotName.MainGun, 0f, 100f, false)]   // behind: outside it
    [InlineData("MachineGun", TurretSlotName.MainGun, -100f, 0f, false)]  // to the side: outside it
    [InlineData("Shotgun", TurretSlotName.SmallLeft, 0f, -100f, true)]    // the left nose mount covers ahead
    [InlineData("Shotgun", TurretSlotName.SmallLeft, -100f, 0f, false)]   // ...but not the ship's flank
    [InlineData("Shotgun", TurretSlotName.SmallBack, 0f, 100f, true)]     // the back mount covers behind
    public void TestMountedWeaponCoversIntendedArc(string weaponName, string slotName, float targetX, float targetY, bool expectedToFire)
    {
        var weapon = WeaponType.FromName(weaponName);
        Assert.NotNull(weapon);

        var em = new EntityManager();
        var playerEntity = em.CreateEntity();
        em.AddComponent(playerEntity, new Position(Vector2.Zero));
        em.AddComponent(playerEntity, new Velocity(Vector2.Zero));
        em.AddComponent(playerEntity, new Player(Thrust: 100f, SideThrust: 80f, BackThrust: 40f, Boost: 2.5f, MaxHealth: 10, Radius: 18f, Xp: 0, Level: 1, PickupRadius: 60f, RotationSpeed: 5f));

        foreach (var slot in TurretLayouts.Fighter)
            em.AddComponent(em.CreateEntity(), new TurretSlot(slot));

        var view = new WorldView(em);
        Assert.True(TurretMount.TryFindSlot(view, slotName, out var slotEntity));
        TurretMount.Mount(em, slotEntity, view.GetComponent<TurretSlot>(slotEntity).Definition, weapon!.Value, Vector2.Zero, 0f);

        var asteroid = em.CreateEntity();
        em.AddComponent(asteroid, new Position(new Vector2(targetX, targetY)));
        em.AddComponent(asteroid, new Velocity(Vector2.Zero));
        em.AddComponent(asteroid, new Asteroid(IsSmall: false, Radius: 30f));
        em.AddComponent(playerEntity, new PrimaryTarget(asteroid));

        // A few ticks: enough for a mount whose target sits off the arc centre to slew onto it.
        for (int tick = 0; tick < 10; tick++)
        {
            var commands = new CommandBuffer();
            new TurretFiringSystem().Update(new WorldView(em), 1f / 60f, commands);
            commands.Apply(em);
        }

        bool fired = em.GetEntitiesWithComponents<Ammo>().Count() > 0;
        Assert.Equal(expectedToFire, fired);
    }

    private static EntityManager CreateEnemyFiringWorld(Vector2 shipPos, Vector2 shipVel, float shipAngle, Vector2 playerPos, Vector2 playerVel)
    {
        var em = new EntityManager();

        var shipEntity = em.CreateEntity();
        em.AddComponent(shipEntity, new Position(shipPos));
        em.AddComponent(shipEntity, new Velocity(shipVel));
        em.AddComponent(shipEntity, new Rotation(shipAngle));
        em.AddComponent(shipEntity, new EnemyShip(Radius: 20f, Speed: 65f, TurnRate: 1f, FiringRange: 700f, TurretFireRate: 1.5f, TurretAmmoSpeed: 200f, Acceleration: 45f, GraphicsId: 0));
        em.AddComponent(shipEntity, new Turret(Weapon: new WeaponStats(1.5f, 200f, KickbackForce: 0f, PelletCount: 1, Scatter: 0f), WeaponName: "EnemyWeapon", ArcAngle: MathF.PI / 8f, Range: 1200f, IsEnemy: true));

        var playerEntity = em.CreateEntity();
        em.AddComponent(playerEntity, new Position(playerPos));
        em.AddComponent(playerEntity, new Velocity(playerVel));
        em.AddComponent(playerEntity, new Player(Thrust: 100f, SideThrust: 80f, BackThrust: 40f, Boost: 2.5f, MaxHealth: 10, Radius: 18f, Xp: 0, Level: 1, PickupRadius: 60f, RotationSpeed: 5f));

        return em;
    }

    private static int RunFiringPass(EntityManager em)
    {
        var commands = new CommandBuffer();
        new TurretFiringSystem().Update(new WorldView(em), 1f / 60f, commands);
        commands.Apply(em);
        return em.GetEntitiesWithComponents<Ammo>().Count();
    }

    [Fact]
    public void TestEnemyFiresWhenHullEdgeIsInArc()
    {
        // Player center is 13 deg off axis (outside the 11.25 deg half-arc),
        // but the hull edge is inside: asin(18/300) = 3.4 deg margin.
        float angle = MathF.PI * 13f / 180f;
        var em = CreateEnemyFiringWorld(Vector2.Zero, Vector2.Zero, MathF.PI / 2f, new Vector2(300f * (float)Math.Cos(angle), 300f * (float)Math.Sin(angle)), Vector2.Zero);

        Assert.True(RunFiringPass(em) > 0, "Expected enemy to fire when hull edge is inside the arc");
    }

    [Fact]
    public void TestEnemyFiresWhenHullEdgeIsInRange()
    {
        // Player center at 710 px is beyond FiringRange (700), but hull edge (710 - 18) is in range.
        var em = CreateEnemyFiringWorld(Vector2.Zero, Vector2.Zero, MathF.PI / 2f, new Vector2(710f, 0f), Vector2.Zero);

        Assert.True(RunFiringPass(em) > 0, "Expected enemy to fire when hull edge is in range");
    }

    [Fact]
    public void TestEnemyDoesNotFireAtOwnMines()
    {
        var em = CreateEnemyFiringWorld(Vector2.Zero, Vector2.Zero, MathF.PI / 2f, new Vector2(5000f, 0f), Vector2.Zero);

        var mineEntity = em.CreateEntity();
        em.AddComponent(mineEntity, new Position(new Vector2(200f, 0f)));
        em.AddComponent(mineEntity, new Velocity(Vector2.Zero));
        em.AddComponent(mineEntity, new EnemyMine(MineSize.Large, Speed: 10f, Angle: MathF.PI / 2f));

        int ammoCount = RunFiringPass(em);
        Assert.True(ammoCount == 0, $"Enemy fired {ammoCount} shots at its own mine");
    }

    [Fact]
    public void TestEnemyAmmoInheritsShipVelocity()
    {
        // Ship drifts sideways at 80 px/s while player sits dead ahead.
        // Lead aim must cancel the drift: world velocity y stays near zero.
        var em = CreateEnemyFiringWorld(Vector2.Zero, new Vector2(0f, 80f), MathF.PI / 2f, new Vector2(500f, 0f), Vector2.Zero);

        Assert.True(RunFiringPass(em) > 0, "Expected enemy to fire at player dead ahead");

        var (ammoEntity, ammo) = em.GetEntitiesWithComponents<Ammo>().FirstOrDefault();
        Assert.True(ammoEntity.Value >= 0, "Expected enemy ammo to be spawned");
        var vel = ammo.Velocity;

        var relativeVel = vel - new Vector2(0f, 80f); // strip inherited ship velocity
        Assert.InRange(relativeVel.Magnitude, 170f, 230f); // 200 px/s +/- 15% spawn variation

        // The lead is solved for the speed this round actually leaves at, and from the muzzle it leaves
        // from, so the round's world line runs onto the player wherever its speed landed: at the nominal
        // speed alone, the 80 px/s drift would put it ~150 px off at this range.
        var spawn = em.GetComponent<Position>(ammoEntity).Value;
        var toPlayer = new Vector2(500f, 0f) - spawn;
        var lineDir = vel / vel.Magnitude;
        float along = toPlayer.X * lineDir.X + toPlayer.Y * lineDir.Y;
        float offLine = (toPlayer - lineDir * along).Magnitude;
        Assert.True(offLine <= 1f, $"Round runs {offLine} px past the player it was aimed at");
    }

    private static void AddAutoTurretWorld(EntityManager em, WeaponStats weapon)
    {
        var playerEntity = em.CreateEntity();
        em.AddComponent(playerEntity, new Position(new Vector2(100f, 100f)));
        em.AddComponent(playerEntity, new Velocity(Vector2.Zero));
        em.AddComponent(playerEntity, new Player(Thrust: 100f, SideThrust: 80f, BackThrust: 40f, Boost: 2.5f, MaxHealth: 10));

        var turretEntity = em.CreateEntity();
        em.AddComponent(turretEntity, new Position(Vector2.Zero));
        em.AddComponent(turretEntity, new Rotation(0f));
        em.AddComponent(turretEntity, new Turret(
            Weapon: weapon, WeaponName: "TestWeapon", ArcAngle: MathF.PI / 2f, Range: 300f, AutoTarget: true));
    }

    private static void AddShipForTargeting(EntityManager em, Vector2 position, bool dead)
    {
        var ship = em.CreateEntity();
        em.AddComponent(ship, new Position(position));
        em.AddComponent(ship, new Velocity(Vector2.Zero));
        em.AddComponent(ship, new Rotation(0f));
        em.AddComponent(ship, new EnemyShip(Radius: 18f, Speed: 50f, TurnRate: 1f, FiringRange: 300f, TurretFireRate: 2f, TurretAmmoSpeed: 150f, Acceleration: 30f, GraphicsId: 0));
        em.AddComponent(ship, new Health(10, 10));
        if (dead) em.AddComponent(ship, new Dead());
    }

    [Fact]
    public void AutoTarget_HoldsFireWhenTheOnlyShipIsADeadWreck()
    {
        var em = new EntityManager();
        AddAutoTurretWorld(em, new WeaponStats(FireRate: 5f, AmmoSpeed: 500f, KickbackForce: 0f, PelletCount: 1, Scatter: 0f, Damage: 1));
        AddShipForTargeting(em, new Vector2(0f, -100f), dead: true);

        var commands = new CommandBuffer();
        new TurretFiringSystem().Update(new WorldView(em), 1f / 60f, commands);
        commands.Apply(em);

        Assert.Equal(0, em.GetEntitiesWithComponents<Ammo>().Count());
    }

    [Fact]
    public void AutoTarget_TakesTheLiveShipBesideACloserWreck()
    {
        var em = new EntityManager();
        AddAutoTurretWorld(em, new WeaponStats(FireRate: 5f, AmmoSpeed: 500f, KickbackForce: 0f, PelletCount: 1, Scatter: 0f, Damage: 1));
        AddShipForTargeting(em, new Vector2(60f, -100f), dead: true);   // nearer, but already dead
        AddShipForTargeting(em, new Vector2(0f, -200f), dead: false);   // the live target straight ahead

        var commands = new CommandBuffer();
        new TurretFiringSystem().Update(new WorldView(em), 1f / 60f, commands);
        commands.Apply(em);

        Assert.True(em.GetEntitiesWithComponents<Ammo, Velocity>().TryFirst(out var shotTuple));
        var dir = shotTuple.Value2.Value;
        dir = dir / dir.Magnitude;
        Assert.True(Vector2.Dot(dir, new Vector2(0f, -1f)) > 0.99f, "the round aims at the wreck instead of the live ship");
    }

    [Fact]
    public void HitscanAutoTarget_BeamsTheLiveShipNotTheWreck()
    {
        var em = new EntityManager();
        AddAutoTurretWorld(em, new WeaponStats(FireRate: 5f, AmmoSpeed: 0f, KickbackForce: 0f, PelletCount: 1, Scatter: 0f, Damage: 1, Hitscan: true));
        AddShipForTargeting(em, new Vector2(60f, -100f), dead: true);
        AddShipForTargeting(em, new Vector2(0f, -200f), dead: false);

        var commands = new CommandBuffer();
        new TurretFiringSystem().Update(new WorldView(em), 1f / 60f, commands);
        commands.Apply(em);

        Assert.True(em.GetEntitiesWithComponents<LaserBeam>().TryFirst(out var beamTuple));
        Assert.True(Vector2.Dot(beamTuple.Value1.Direction, new Vector2(0f, -1f)) > 0.99f, "the beam aims at the wreck instead of the live ship");
    }
}
