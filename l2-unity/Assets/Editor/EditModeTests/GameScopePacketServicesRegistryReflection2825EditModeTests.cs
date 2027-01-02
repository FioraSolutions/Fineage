using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;

/// <summary>#2825 PR B: guard that game-scope registry registration stays explicit.</summary>
public sealed class GameScopePacketServicesRegistryReflection2825EditModeTests
{
    static readonly HashSet<string> RegisteredInGameScopeRegistry = new(StringComparer.Ordinal)
    {
        "LocatorApplyIncomingPacketServices",
        "NetworkingPacketServices",
        "ControllerPacketServices",
        "GamePacketServices",
        "DomainPacketServices",
        "WorldApplyPacketServices",
        "ItemPacketServices",
        "AnimationPacketServices",
        "ActionAvailabilityPacketServices",
        "StatsConverterPacketServices",
        "CombatPacketServices",
        "ServicePacketServices",
        "LocatorApplyIncomingPacketServices",
        "QueueApplyIncomingPacketServices",
        "SkillCastPipelinePacketServices",
        "VisibilityPacketServices",
        "ZoneTransitionPacketServices",
    };

    /// <summary>Static *PacketServices with bind fields not yet wired through <see cref="GameScopePacketServicesRegistry"/>.</summary>
    static readonly HashSet<string> KnownOpenAfter2825PrB = new(StringComparer.Ordinal)
    {
        "ActionPacketServices",
        "AudioPacketServices",
        "AuxiliaryGameUIPacketServices",
        "CameraPacketServices",
        "CharacterPacketServices",
        "ClanPacketServices",
        "CraftPacketServices",
        "DialogBoxPacketServices",
        "DiRuntimePacketServices",
        "DispatcherPacketServices",
        "DragIconPacketServices",
        "EntityActionPacketServices",
        "EntityPacketServices",
        "GameEventPacketServices",
        "GameWindowPacketServices",
        "GeodataPacketServices",
        "GlobalEffectsPacketServices",
        "GravityNpcPacketServices",
        "HitPacketServices",
        "HudCorePacketServices",
        "IconPacketServices",
        "InventoryPacketServices",
        "ItemEnchantPacketServices",
        "LobbyUiPacketServices",
        "LoginPacketServices",
        "ManagerInteractionPacketServices",
        "ManufacturePacketServices",
        "MerchantPacketServices",
        "MessagePacketServices",
        "MoveAllCharactersPacketServices",
        "MultiSellPacketServices",
        "MusicPacketServices",
        "NameplatePacketServices",
        "ObjectPoolPacketServices",
        "PartyPacketServices",
        "PetStatusPacketServices",
        "PetWindowPacketServices",
        "PlayerStatePacketServices",
        "ProjectilePacketServices",
        "QuantityInputPacketServices",
        "RenderingPacketServices",
        "SceneLoaderUiPacketServices",
        "ShortcutPacketServices",
        "SkillExecutorPacketServices",
        "SkillLearnPacketServices",
        "SkillbarPacketServices",
        "SkyPacketServices",
        "SpineProceduralPacketServices",
        "SystemMessagePacketServices",
        "SystemUIPacketServices",
        "TablePacketServices",
        "TargetPacketServices",
        "ToolTipSimplePacketServices",
        "TradePacketServices",
        "TutorialPacketServices",
        "WorldClockPacketServices",
        "WorldPacketServices",
    };

    [Test]
    public void UnbindGameScope_implementations_are_registered_or_explicitly_open()
    {
        HashSet<string> withUnbind = FindTypesWithMethod("UnbindGameScope");
        var unregisteredUnbind = withUnbind
            .Where(name => !RegisteredInGameScopeRegistry.Contains(name))
            .ToList();
        Assert.That(
            unregisteredUnbind,
            Is.Empty,
            "Add these *PacketServices types to GameScopePacketServicesRegistry or give them a deliberate app-scope owner: "
            + string.Join(", ", unregisteredUnbind));

        HashSet<string> discoveredOpen = DiscoverOpenPacketServicesWithStaticBindFields();
        Assert.That(
            discoveredOpen,
            Is.EquivalentTo(KnownOpenAfter2825PrB),
            "Update KnownOpenAfter2825PrB when registering another game-scope *PacketServices class.\n"
            + "Discovered open: "
            + string.Join(", ", discoveredOpen.OrderBy(x => x, StringComparer.Ordinal))
            + "\nExpected open: "
            + string.Join(", ", KnownOpenAfter2825PrB.OrderBy(x => x, StringComparer.Ordinal)));
    }

    static HashSet<string> FindTypesWithMethod(string methodName)
    {
        var result = new HashSet<string>(StringComparer.Ordinal);
        foreach (Type type in TypeCache())
        {
            if (type.Name.EndsWith("PacketServices", StringComparison.Ordinal) && type.IsAbstract && type.IsSealed)
            {
                MethodInfo method = type.GetMethod(
                    methodName,
                    BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly);
                if (method == null)
                {
                    method = type.GetMethod(methodName, BindingFlags.Public | BindingFlags.Static);
                }

                if (method != null && method.GetParameters().Length == 0)
                    result.Add(type.Name);
            }
        }

        return result;
    }

    static HashSet<string> DiscoverOpenPacketServicesWithStaticBindFields()
    {
        var open = new HashSet<string>(StringComparer.Ordinal);
        foreach (Type type in TypeCache())
        {
            if (!type.Name.EndsWith("PacketServices", StringComparison.Ordinal))
                continue;
            if (!type.IsAbstract || !type.IsSealed)
                continue;
            if (RegisteredInGameScopeRegistry.Contains(type.Name))
                continue;
            if (!HasPrivateStaticReferenceField(type))
                continue;
            open.Add(type.Name);
        }

        return open;
    }

    static bool HasPrivateStaticReferenceField(Type type)
    {
        foreach (FieldInfo field in type.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
        {
            if (!field.IsStatic)
                continue;
            if (field.IsLiteral)
                continue;
                if (!field.FieldType.IsClass && !field.FieldType.IsInterface)
                    continue;
                if (field.Name.StartsWith("_", StringComparison.Ordinal))
                    return true;
        }

        return false;
    }

    static IEnumerable<Type> TypeCache()
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            if (assembly.IsDynamic)
                continue;
            string name = assembly.GetName().Name ?? string.Empty;
            if (!name.StartsWith("Fineage", StringComparison.Ordinal)
                && !name.StartsWith("Assembly-CSharp", StringComparison.Ordinal))
            {
                continue;
            }

            Type[] types;
            try
            {
                types = assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException ex)
            {
                types = ex.Types.Where(t => t != null).ToArray();
            }

            foreach (Type type in types)
            {
                if (type == null || !seen.Add(type.FullName))
                    continue;
                yield return type;
            }
        }
    }
}