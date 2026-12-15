using G29 = LogitechG29.Runtime.LogitechG29;
using UnityEngine;

public class G29Debug : MonoBehaviour
{
    private void Update()
    {
        var wheel = G29.Current;

        if (wheel == null || !wheel.IsConnected)
            return;

        Debug.Log($"Steering: {wheel.Steering.ReadValue():F2}");
    }
}
