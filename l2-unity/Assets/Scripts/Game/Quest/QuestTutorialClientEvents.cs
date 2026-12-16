using System;
using System.Collections.Generic;

public static class QuestTutorialClientEvents
{
    static readonly HashSet<int> _enabled = new();

    public static void SetEnabled(int eventId, bool on)
    {
        if (eventId == 0)
        {
            if (on)
                _enabled.Clear();
            return;
        }

        if (eventId < 0)
            throw new InvalidOperationException("[Tutorial] EnableClientEvent eventId=" + eventId + " is invalid.");

        InterludeTutorialClientEventCatalog.ResolveTrigger(eventId);

        if (on)
            _enabled.Add(eventId);
        else
            _enabled.Remove(eventId);
    }

    public static bool IsEnabled(int eventId) => eventId > 0 && _enabled.Contains(eventId);

    /// <summary>Fires every armed event that shares this retail detector (then disarms each fired id).</summary>
    public static void TryFireByTrigger(InterludeTutorialClientEventTrigger trigger)
    {
        if (_enabled.Count == 0)
            return;

        var fired = new List<int>();
        foreach (int eventId in _enabled)
        {
            if (InterludeTutorialClientEventCatalog.ResolveTrigger(eventId) != trigger)
                continue;
            fired.Add(eventId);
        }

        for (int i = 0; i < fired.Count; i++)
            FireOnce(fired[i]);
    }

    static void FireOnce(int eventId)
    {
        if (!_enabled.Remove(eventId))
            return;

        if (!ZoneCommands.Send(new RequestTutorialClientEventCommand(eventId)))
        {
            throw new InvalidOperationException(
                "[Tutorial] RequestTutorialClientEvent eventId=" + eventId
                + " was not sent — ZoneCommands has no connected transport.");
        }
    }
}