namespace Spacevors.Domain;

public class CommandProcessor
{
    private readonly EntityManager _em;

    public CommandProcessor(EntityManager em)
    {
        _em = em;
    }

    public void Process(IEnumerable<ICommand> commands)
    {
        // The list preserves command order for deterministic storage layout; the set makes
        // deduplication constant-time instead of scanning the list for every destroy.
        var destroyEntities = new List<Entity>();
        var destroySet = new HashSet<Entity>();

        foreach (var cmd in commands)
        {
            if (cmd is CreateEntityWithComponentsCommand createCmd)
            {
                var entity = _em.CreateEntity();
                foreach (var component in createCmd.InitialComponents)
                    component.Apply(_em, entity);
            }
            else if (cmd is DestroyEntityCommand destroyCmd)
            {
                if (destroySet.Add(destroyCmd.Entity))
                    destroyEntities.Add(destroyCmd.Entity);
            }
            else if (cmd is IApplyCommand applyCmd)
            {
                applyCmd.Apply(_em);
            }
        }

        foreach (var entity in destroyEntities)
        {
            _em.DestroyEntity(entity);
        }
    }
}
