using System;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// EditMode tests do not run <see cref="MonoBehaviour"/> lifecycle when components are added with
/// <see cref="GameObject.AddComponent{T}"/>; invoke declared <c>Awake</c> explicitly when a test
/// exercises production entry points that depend on it.
/// </summary>
static class EditModeMonoBehaviourLifecycle
{
    public static void InvokeDeclaredAwake(Component component)
    {
        if (component == null)
            throw new ArgumentNullException(nameof(component));

        Type type = component.GetType();
        while (type != null && type != typeof(object))
        {
            MethodInfo declared = type.GetMethod(
                "Awake",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
            if (declared != null)
            {
                declared.Invoke(component, null);
                return;
            }

            type = type.BaseType;
        }

        Assert.Fail("no Awake() found on " + component.GetType().Name);
    }
}