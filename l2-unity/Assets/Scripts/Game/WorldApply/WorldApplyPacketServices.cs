using System;

public static partial class WorldApplyPacketServices
{
    private static PlayerController _player;
    private static EventBus _bus;
    private static World _gameWorld;
    private static GameManager _manager;
    private static IWorldDomainSink _domain;
    private static WorldPacketApply _worldApply;


    public static PlayerController Player
    {
        get
        {
            PlayerController cached = UnityStaticRef.Alive(_player);
            if (cached != null)
                return cached;
            return NetworkingPacketServices.Player;
        }
    }

    public static EventBus Bus
    {
        get
        {
            EventBus cached = UnityStaticRef.Alive(_bus);
            if (cached != null)
                return cached;
            return GamePacketServices.Bus;
        }
    }

    public static World GameWorld
    {
        get
        {
            World cached = UnityStaticRef.Alive(_gameWorld);
            if (cached != null)
                return cached;
            return NetworkingPacketServices.GameWorld;
        }
    }

    public static GameManager Manager
    {
        get
        {
            GameManager cached = UnityStaticRef.Alive(_manager);
            if (cached != null)
                return cached;
            if (NetGameHost.TryGet() is GameManager hosted)
                return UnityStaticRef.Alive(hosted);
            return NetworkingPacketServices.Manager;
        }
    }

    public static IWorldDomainSink Domain
    {
        get
        {
            IWorldDomainSink cached = UnityStaticRef.Alive(_domain);
            if (cached != null)
                return cached;
            return NetworkingPacketServices.Domain;
        }
    }

    public static WorldPacketApply WorldApply =>
        _worldApply != null ? _worldApply : NetworkingPacketServices.WorldApply;




}
