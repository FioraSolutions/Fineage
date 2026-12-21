using NUnit.Framework;
using UnityEngine;

/// <summary>
/// #2608: NPC say boxes anchor to the speaker's own head projection and are hidden
/// (never parked on the player / screen centre) when the speaker is not projectable.
/// </summary>
public sealed class OverheadChatSayAnchorEditModeTests
{
    GameObject _camGo;
    Camera _cam;

    [SetUp]
    public void SetUp()
    {
        _camGo = new GameObject("OverheadSayTestCamera");
        _cam = _camGo.AddComponent<Camera>();
        _cam.pixelRect = new Rect(0f, 0f, 1280f, 720f);
        _cam.fieldOfView = 60f;
        _camGo.transform.position = Vector3.zero;
        _camGo.transform.rotation = Quaternion.identity; // looks down +Z
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(_camGo);
    }

    [Test]
    public void Known_npc_speaker_anchors_to_its_head_projection_not_screen_centre()
    {
        Vector3 npcHead = new Vector3(3f, 1.8f, 10f);
        Vector3 expected = _cam.WorldToScreenPoint(npcHead);

        bool shown = OverheadChatSay.TryResolveSpeakerScreenBottom(_cam, true, npcHead, 14f, out Vector2 bottom);

        Assert.IsTrue(shown);
        Vector2 layout = L2NameplateScreenLayout.ResolveSayBottomLeft(_cam.pixelHeight, expected.x, expected.y, 14f);
        Assert.AreEqual(layout.x, bottom.x, 0.01f);
        Assert.AreEqual(layout.y, bottom.y, 0.01f);
        Assert.Greater(expected.x, _cam.pixelWidth * 0.5f + 50f, "NPC to the right must not land on the centred player");
    }

    [Test]
    public void Behind_camera_npc_speaker_is_hidden()
    {
        Vector3 behind = new Vector3(0f, 1.8f, -10f);
        Assert.IsFalse(OverheadChatSay.TryResolveSpeakerScreenBottom(_cam, true, behind, 14f, out Vector2 bottom));
        Assert.AreEqual(Vector2.zero, bottom);
    }

    [Test]
    public void Off_viewport_npc_speaker_is_hidden()
    {
        Vector3 farLeft = new Vector3(-200f, 1.8f, 10f);
        Assert.IsFalse(OverheadChatSay.TryResolveSpeakerScreenBottom(_cam, true, farLeft, 14f, out _));
    }

    [Test]
    public void Despawned_or_culled_speaker_is_hidden_even_if_anchor_projects()
    {
        Vector3 inFront = new Vector3(0f, 1.8f, 10f);
        Assert.IsFalse(OverheadChatSay.TryResolveSpeakerScreenBottom(_cam, false, inFront, 14f, out Vector2 bottom));
        Assert.AreEqual(Vector2.zero, bottom);
    }

    [Test]
    public void Missing_camera_hides_box()
    {
        Assert.IsFalse(OverheadChatSay.TryResolveSpeakerScreenBottom(null, true, Vector3.forward, 14f, out _));
    }

    [Test]
    public void Speaker_alive_requires_spawned_active_entity()
    {
        Assert.IsFalse(OverheadChatSay.IsSpeakerAlive(null));

        GameObject npc = new GameObject("NpcSpeaker");
        try
        {
            Entity entity = npc.AddComponent<Entity>();
            Assert.IsTrue(OverheadChatSay.IsSpeakerAlive(entity));
            npc.SetActive(false); // culled / pooled
            Assert.IsFalse(OverheadChatSay.IsSpeakerAlive(entity));
        }
        finally
        {
            Object.DestroyImmediate(npc);
        }
    }

    [Test]
    public void Unknown_npc_object_id_creates_no_box()
    {
        int before = OverheadChatSay.LiveCount;
        OverheadChatSay.Show(987654321, "Where has he gone?", NetChat.All);
        Assert.AreEqual(before, OverheadChatSay.LiveCount);
        Assert.IsNull(GameObject.Find("OverheadSay"));
    }

    [Test]
    public void Is_on_screen_rejects_behind_and_nan()
    {
        Assert.IsFalse(OverheadChatSay.IsOnScreen(new Vector3(640f, 360f, -1f), 1280f, 720f));
        Assert.IsFalse(OverheadChatSay.IsOnScreen(new Vector3(float.NaN, 360f, 5f), 1280f, 720f));
        Assert.IsTrue(OverheadChatSay.IsOnScreen(new Vector3(640f, 360f, 5f), 1280f, 720f));
    }
}
