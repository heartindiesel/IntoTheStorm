using UnityEngine;
using Unity.XR.CoreUtils;

/// <summary>Moves the existing tracked rig to a scene-local room and restores it on Resume.</summary>
public class PauseRoomController : MonoBehaviour
{
    [SerializeField] private XROrigin xrOrigin;
    [SerializeField] private GameObject roomRoot;
    [Tooltip("Floor position; forward points toward the menu.")]
    [SerializeField] private Transform entryPoint;
    [Tooltip("Ship follow and locomotion that must not move the rig while paused.")]
    [SerializeField] private Behaviour[] suspendWhileInRoom;
    private GameManager game;
    private Vector3 savedPosition;
    private Quaternion savedRotation;
    private bool[] savedEnabled;
    public bool InRoom { get; private set; }

    private void OnEnable()
    {
        game = GameManager.Instance;
        if (game != null) game.StateChanged += Refresh;
        if (roomRoot != null) roomRoot.SetActive(false);
        if (game != null) Refresh(game.CurrentState);
    }

    private void Refresh(GameManager.GameState state)
    {
        if (PauseMenuController.ShowsRoom(state)) EnterRoom();
        else LeaveRoom();
    }

    private void EnterRoom()
    {
        if (InRoom) return;
        if (xrOrigin == null || xrOrigin.Camera == null || entryPoint == null || roomRoot == null)
        {
            Debug.LogWarning("PauseRoomController: assign XR Origin, room and entry point.", this);
            return;
        }
        xrOrigin.Camera.GetComponent<DesktopMapView>()?.ResetView();
        if (suspendWhileInRoom != null)
            foreach (var behaviour in suspendWhileInRoom)
                if (behaviour is VRPlayerShipFollow follow) follow.ClearHitShake();
        savedPosition = xrOrigin.transform.position;
        savedRotation = xrOrigin.transform.rotation;
        savedEnabled = new bool[suspendWhileInRoom != null ? suspendWhileInRoom.Length : 0];
        for (int i = 0; i < savedEnabled.Length; i++)
        {
            Behaviour target = suspendWhileInRoom[i];
            if (target == null || target == this) continue;
            savedEnabled[i] = target.enabled;
            target.enabled = false;
        }
        InRoom = true;
        roomRoot.SetActive(true);
        // Correct for room-scale head offsets while preserving the player's tracked height.
        xrOrigin.MatchOriginUpCameraForward(Vector3.up, entryPoint.forward);
        float height = Vector3.Dot(xrOrigin.Camera.transform.position - xrOrigin.Origin.transform.position,
            Vector3.up);
        Vector3 destination = entryPoint.position + Vector3.up * height;
        xrOrigin.Origin.transform.position += destination - xrOrigin.Camera.transform.position;
    }

    private void LeaveRoom()
    {
        if (!InRoom) return;
        InRoom = false;
        if (xrOrigin != null) xrOrigin.transform.SetPositionAndRotation(savedPosition, savedRotation);
        for (int i = 0; savedEnabled != null && i < savedEnabled.Length; i++)
            if (suspendWhileInRoom[i] != null && suspendWhileInRoom[i] != this)
                suspendWhileInRoom[i].enabled = savedEnabled[i];
        savedEnabled = null;
        if (roomRoot != null) roomRoot.SetActive(false);
    }

    private void OnDisable()
    {
        if (game != null) game.StateChanged -= Refresh;
        LeaveRoom();
    }
}
