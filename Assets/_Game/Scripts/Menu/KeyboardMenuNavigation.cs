using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

internal sealed class KeyboardMenuNavigation
{
    private InputAction navigate;
    private InputAction submit;
    private InputAction back;
    private Action onBack;

    internal void Enable(Action onBack)
    {
        this.onBack = onBack;
        var actions = Resources.Load<InputActionAsset>("ShipControlls");
        navigate = GameInputActions.AcquireAction(actions?.FindAction("UI/Navigate"));
        submit = GameInputActions.AcquireAction(actions?.FindAction("UI/Submit"));
        back = GameInputActions.AcquireAction(actions?.FindAction("UI/MozaBack"));
    }

    internal void Disable()
    {
        GameInputActions.Release(navigate);
        GameInputActions.Release(submit);
        GameInputActions.Release(back);
        navigate = null;
        submit = null;
        back = null;
        onBack = null;
    }

    public static void SelectFirst(GameObject panel)
    {
        var events = EventSystem.current;
        if (events == null || panel == null || !panel.activeInHierarchy) return;
        foreach (var selectable in panel.GetComponentsInChildren<Selectable>())
        {
            if (!selectable.IsActive() || !selectable.IsInteractable() || selectable.navigation.mode == Navigation.Mode.None) continue;
            events.SetSelectedGameObject(selectable.gameObject);
            return;
        }
        events.SetSelectedGameObject(null);
    }

    internal void Process(GameObject panel)
    {
        var events = EventSystem.current;
        if (events == null || !events.sendNavigationEvents || panel == null || !panel.activeInHierarchy) return;

        if (back != null && back.WasPerformedThisFrame())
        {
            foreach (var dropdown in panel.GetComponentsInChildren<TMPro.TMP_Dropdown>())
            {
                if (!dropdown.IsExpanded) continue;
                dropdown.Hide();
                return;
            }
            onBack?.Invoke();
            return;
        }

        var move = navigate != null && navigate.WasPerformedThisFrame() ? navigate.ReadValue<Vector2>() : Vector2.zero;
        bool submitted = submit != null && submit.WasPerformedThisFrame();
        if (move == Vector2.zero && !submitted) return;

        var selected = events.currentSelectedGameObject;
        if (selected == null || !selected.activeInHierarchy || !selected.transform.IsChildOf(panel.transform))
        {
            SelectFirst(panel);
            return;
        }
        if (move != Vector2.zero)
        {
            MoveDirection direction;
            if (Mathf.Abs(move.x) > Mathf.Abs(move.y))
                direction = move.x > 0 ? MoveDirection.Right : MoveDirection.Left;
            else
                direction = move.y > 0 ? MoveDirection.Up : MoveDirection.Down;
            var data = new AxisEventData(events) { moveVector = move, moveDir = direction };
            ExecuteEvents.Execute(selected, data, ExecuteEvents.moveHandler);
        }
        else
            ExecuteEvents.Execute(selected, new BaseEventData(events), ExecuteEvents.submitHandler);
    }
}
