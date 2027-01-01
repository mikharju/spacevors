using Spacevors.Domain;
using Spacevors.Domain.Components;
using Xunit;

namespace Tests;

public class CommandProcessorTest
{
    [Fact]
    public void TestCreateEntityWithComponents()
    {
        var em = new EntityManager();
        
        // Create an entity with Position and Ammo using CommandBuffer
        var commands = new CommandBuffer();
        commands.AddEntity(new Position(new Vector2(10f, 20f)), new Velocity(new Vector2(5f, 5f)), new Ammo(new Vector2(100f, 100f), 3f, 2f, false, 1));
        
        commands.Apply(em);
        
        // Verify entity was created with all components
        var ammoEntities = em.GetEntitiesWithComponents<Ammo>().ToList();
        Assert.Single(ammoEntities);
        
        var ammoComponents = em.GetEntitiesWithComponents<Ammo>().ToList();
        Assert.Single(ammoComponents);
        
        var (entity, ammo) = ammoComponents[0];
        Assert.Equal(3f, ammo.Radius);
        Assert.Equal(2f, ammo.Lifetime);
    }

    [Fact]
    public void RemoveComponentCommand_IsApplied()
    {
        var em = new EntityManager();
        var entity = em.CreateEntity();
        em.AddComponent(entity, new Position(new Vector2(10f, 20f)));

        var commands = new CommandBuffer();
        commands.Add(new RemoveComponentCommand<Position>(entity));
        commands.Apply(em);

        Assert.False(em.HasComponent<Position>(entity), "Position should be removed via command");
    }

    [Fact]
    public void DuplicateDestroyCommands_DestroyOnceAndKeepOthers()
    {
        var em = new EntityManager();
        var a = em.CreateEntity();
        em.AddComponent(a, new Position(new Vector2(1f, 1f)));
        var b = em.CreateEntity();
        em.AddComponent(b, new Position(new Vector2(2f, 2f)));

        var commands = new CommandBuffer();
        commands.Add(new DestroyEntityCommand(a));
        commands.Add(new DestroyEntityCommand(a));
        commands.Add(new DestroyEntityCommand(b));
        commands.Apply(em);

        Assert.False(em.HasComponent<Position>(a));
        Assert.False(em.HasComponent<Position>(b));
        Assert.Equal(0, em.GetEntitiesWithComponents<Position>().Count());
    }

    [Fact]
    public void DuplicateDestroyCommands_PreserveFirstDestroyOrder()
    {
        var em = new EntityManager();
        var entities = new Entity[5];
        for (int i = 0; i < entities.Length; i++)
        {
            entities[i] = em.CreateEntity();
            em.AddComponent(entities[i], new Position(new Vector2(i, i)));
        }

        var commands = new CommandBuffer();
        foreach (int index in new[] { 1, 0, 2, 1, 0, 2 })
            commands.Add(new DestroyEntityCommand(entities[index]));
        commands.Apply(em);

        var remaining = em.GetEntitiesWithComponents<Position>().ToList();
        Assert.Equal(new[] { entities[3], entities[4] }, remaining.Select(item => item.Entity));
    }
}
