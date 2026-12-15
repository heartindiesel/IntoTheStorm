using System.Collections;
using Unity.Mathematics;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Visuals;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

#if XR_HANDS_1_5_OR_NEWER
using UnityEngine.XR.Hands;
#endif

namespace UnityEngine.XR.Interaction.Toolkit.XRHandLocomotion
{




    public class JoystickPinchHandGesture : MonoBehaviour
    {
#if XR_HANDS_1_5_OR_NEWER



        [SerializeField]
        XRHandJointID m_JoystickAttachInputJointID = XRHandJointID.IndexTip;
#endif




        [SerializeField]
        float m_Radius = 0.02f;




        [SerializeField]
        float m_RotationSmoothingValue = 0.2f;




        [SerializeField]
        XRInteractorLineVisual m_XRInteractorLineVisual;




        [SerializeField]
        XRRayInteractor m_XRRayInteractor;




        [SerializeField]
        Transform m_AttachTransformRotationTarget;




        [SerializeField]
        Transform m_AttachTransformForRotation;




        [SerializeField]
        Transform m_NavigatorUI;




        [SerializeField]
        Transform m_XROrigin;

#if XR_HANDS_1_5_OR_NEWER
        XRHandJointsUpdatedEventArgs m_LatestHandData;
        Coroutine m_ActivateGestureDetection;
        Pose m_CenterInTrackingSpace;
        Vector3 m_SmoothedRotationCurrent;
        Vector3 m_SmoothedRotationVelocity;
        bool m_JoystickCenterSet;
#endif

        Coroutine m_HoldGestureDetection;
        Transform m_ReticleTransform;

        void OnEnable()
        {
            m_XRRayInteractor.selectEntered.AddListener(OnSelectEntered);

            m_NavigatorUI.gameObject.SetActive(false);
        }

        void OnDisable()
        {
            m_XRRayInteractor.selectEntered.RemoveListener(OnSelectEntered);
        }




        public void StartJoystickPinchGestureTracking()
        {
            if (m_HoldGestureDetection != null)
                StopCoroutine(m_HoldGestureDetection);

            if (m_ReticleTransform == null)
                m_ReticleTransform = m_XRInteractorLineVisual.reticle.transform;

            m_HoldGestureDetection = StartCoroutine(MaintainJoystickMode());
        }




        public void StopJoystickPinchHandGestureTracking()
        {
            StopCoroutine(m_HoldGestureDetection);

#if XR_HANDS_1_5_OR_NEWER
            m_JoystickCenterSet = false;
#endif

            m_AttachTransformForRotation.localRotation = quaternion.identity;

            m_NavigatorUI.gameObject.SetActive(false);
        }

#if XR_HANDS_1_5_OR_NEWER




        public void OnJointsUpdated(XRHandJointsUpdatedEventArgs jointEventArgs)
        {
            m_LatestHandData = jointEventArgs;
        }
#endif

        void OnSelectEntered(SelectEnterEventArgs args)
        {

            var selectingTeleportationAnchor = args.interactableObject.transform.TryGetComponent<TeleportationAnchor>(out _);
            m_NavigatorUI.gameObject.SetActive(!selectingTeleportationAnchor);
        }

        IEnumerator MaintainJoystickMode()
        {
#if XR_HANDS_1_5_OR_NEWER
            const float kInitialRotationTriggerDistanceThreshold = 0.00015f;
            var initialHandPosePosition = Vector3.zero;
            var rotationProcessingThresholdExceeded = false;

            while (isActiveAndEnabled)
            {



                if (m_LatestHandData != null && m_LatestHandData.subsystem.running &&
                    m_LatestHandData.hand.isTracked && m_JoystickAttachInputJointID != XRHandJointID.Invalid &&
                    m_LatestHandData.hand.GetJoint(m_JoystickAttachInputJointID).TryGetPose(out var pose))
                {

                    var initialRotation = pose.rotation;


                    Quaternion palmUpRotation = Quaternion.Inverse(initialRotation);
                    pose.rotation = palmUpRotation;

                    var joystickForward = m_LatestHandData.hand.rootPose.forward;
                    joystickForward.y = 0f;

                    var planeNormal = Vector3.up;
                    if (!m_JoystickCenterSet)
                    {
                        m_CenterInTrackingSpace.position = pose.position;
                        m_CenterInTrackingSpace.rotation = Quaternion.LookRotation(joystickForward, planeNormal);
                        m_JoystickCenterSet = true;

                        initialHandPosePosition = pose.position;

                        var navigatorWorldPosition = m_XROrigin.TransformPoint(pose.position);
                        m_NavigatorUI.position = navigatorWorldPosition;

                        var currentDelta = pose.position - m_CenterInTrackingSpace.position;
                        var projectedDelta = Vector3.ProjectOnPlane(currentDelta, planeNormal);
                        var normalizedInputValue = projectedDelta / m_Radius;
                        var rotatedInputValue = Quaternion.Inverse(m_CenterInTrackingSpace.rotation) * normalizedInputValue;


                        m_SmoothedRotationCurrent = rotatedInputValue;
                    }
                    else if (rotationProcessingThresholdExceeded)
                    {
                        var currentDelta = pose.position - m_CenterInTrackingSpace.position;
                        var projectedDelta = Vector3.ProjectOnPlane(currentDelta, planeNormal);
                        var normalizedInputValue = projectedDelta / m_Radius;
                        var rotatedInputValue = Quaternion.Inverse(m_CenterInTrackingSpace.rotation) * normalizedInputValue;

                        m_SmoothedRotationCurrent = Vector3.SmoothDamp(m_SmoothedRotationCurrent, rotatedInputValue, ref m_SmoothedRotationVelocity, m_RotationSmoothingValue);

                        var forwardOffsetPosition = m_ReticleTransform.TransformPoint(Vector3.forward * 0.5f);
                        m_AttachTransformRotationTarget.position = forwardOffsetPosition;
                        m_AttachTransformRotationTarget.localPosition -= m_SmoothedRotationCurrent * 0.5f;

                        m_AttachTransformForRotation.LookAt(m_AttachTransformRotationTarget.position);
                        m_NavigatorUI.rotation = m_AttachTransformForRotation.rotation;
                    }
                    else
                    {


                        rotationProcessingThresholdExceeded = Vector3.SqrMagnitude(initialHandPosePosition - pose.position) > kInitialRotationTriggerDistanceThreshold;
                    }
                }

                yield return null;
            }
#else
            yield return null;
#endif
        }
    }
}
