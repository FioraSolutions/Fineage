using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

/// <summary>
/// Registers a target entity on <see cref="World"/> for production <see cref="SkillVisualPlayback"/> resolve paths in EditMode.
/// </summary>
public sealed class EditModeSkillVisualTargetHarness : System.IDisposable
{
    readonly List<GameObject> _objects = new List<GameObject>();
    readonly IGameWorld _savedGameWorld;

    public World World { get; }

    public EditModeSkillVisualTargetHarness(int targetObjectId)
    {
        _savedGameWorld = ControllerPacketServices.GameWorld;
        GameObject worldGo = new GameObject("EditModeSkillVisualWorld");
        _objects.Add(worldGo);
        World = worldGo.AddComponent<World>();
        GameObject targetGo = new GameObject("EditModeSkillVisualTarget");
        _objects.Add(targetGo);
        MonsterEntity target = targetGo.AddComponent<MonsterEntity>();
        target.Identity = new EntityIdentity { Id = targetObjectId, EntityType = EntityType.Monster };
        RegisterTarget(World, target);
        ControllerPacketServices.Bind(gameWorld: World);
    }

    public void Dispose()
    {
        ControllerPacketServices.Bind(gameWorld: _savedGameWorld);
        for (int i = _objects.Count - 1; i >= 0; i--)
        {
            GameObject go = _objects[i];
            if (go != null)
                Object.DestroyImmediate(go);
        }
        _objects.Clear();
    }

    static void RegisterTarget(World world, Entity target)
    {
        var entities = new WorldEntityRegistry<Entity>();
        entities.RegisterNpc(target.Identity.Id, target);
        FieldInfo field = typeof(World).GetField("_entities", BindingFlags.Instance | BindingFlags.NonPublic);
        field.SetValue(world, entities);
    }
}