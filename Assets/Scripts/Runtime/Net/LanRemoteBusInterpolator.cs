using CampusBusDriver.Core.Coop;
using CampusBusDriver.Core.Coop.Lan;
using CampusBusDriver.Runtime.Bus;
using UnityEngine;

namespace CampusBusDriver.Runtime.Net
{
    /// <summary>
    /// Interpola la pose de un autobus remoto recibida por red local y la aplica a su
    /// <see cref="Rigidbody"/> cinematico para suavizar el movimiento entre paquetes.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class LanRemoteBusInterpolator : MonoBehaviour
    {
        /// <summary>Constante de suavizado por defecto en segundos.</summary>
        public const float DefaultSmoothingSeconds = 0.09f;

        /// <summary>Distancia a partir de la cual se teletransporta el proxy en metros.</summary>
        public const float SnapDistanceMeters = 12f;

        private BusController _bus;
        private BusDoorController _doorController;

        /// <summary>Franja del jugador propietario del autobus remoto.</summary>
        public CoopPlayerSlot TargetSlot { get; private set; }

        /// <summary>Velocidad objetivo recibida en km/h.</summary>
        public float TargetSpeedKmh { get; private set; }

        /// <summary>Angulo de direccion objetivo recibido.</summary>
        public float TargetSteerAngle { get; private set; }

        /// <summary>Marcha objetivo recibida.</summary>
        public byte TargetGear { get; private set; }

        /// <summary>Indica si el autobus remoto esta frenando.</summary>
        public bool TargetBraking { get; private set; }

        /// <summary>Indica si el limitador de velocidad remoto esta activo.</summary>
        public bool TargetSpeedLimiterEnabled { get; private set; }

        /// <summary>Indica si se ha recibido al menos una pose valida.</summary>
        public bool HasReceivedPose { get; private set; }

        /// <summary>Ultimo numero de secuencia aceptado.</summary>
        public uint LastSequence { get; private set; }

        /// <summary>Posicion objetivo recibida por red.</summary>
        public Vector3 TargetPosition { get; private set; }

        /// <summary>Rotacion objetivo recibida por red.</summary>
        public Quaternion TargetRotation { get; private set; } = Quaternion.identity;

        /// <summary>Enlaza el interpolador con su autobus y controlador de puertas.</summary>
        public void Configure(CoopPlayerSlot slot, BusController bus, BusDoorController doorController)
        {
            TargetSlot = slot;
            _bus = bus;
            _doorController = doorController;
            HasReceivedPose = false;
            LastSequence = 0;
        }

        /// <summary>Acepta una nueva pose remota y actualiza estado visual y de puertas.</summary>
        public void PushRemotePose(LanBusPoseDatagram pose)
        {
            if (HasReceivedPose && pose.Sequence <= LastSequence)
            {
                return;
            }

            LastSequence = pose.Sequence;
            TargetPosition = new Vector3(pose.PosX, pose.PosY, pose.PosZ);
            TargetRotation = new Quaternion(pose.RotX, pose.RotY, pose.RotZ, pose.RotW);
            TargetSpeedKmh = pose.SpeedKmh;
            TargetSteerAngle = pose.SteerAngle;
            TargetGear = pose.Gear;
            TargetBraking = pose.Braking;
            TargetSpeedLimiterEnabled = pose.SpeedLimiterEnabled;

            _doorController?.SetRemoteDoorsOpen(pose.DoorsOpen);
            _bus?.ApplyRemoteProxyVisualState(
                pose.SpeedKmh,
                pose.SteerAngle,
                pose.Gear,
                pose.Braking,
                pose.SpeedLimiterEnabled);

            bool firstPose = !HasReceivedPose;
            HasReceivedPose = true;

            Vector3 currentPosition = _bus != null ? _bus.transform.position : transform.position;
            bool snap = firstPose ||
                        (TargetPosition - currentPosition).sqrMagnitude >
                        SnapDistanceMeters * SnapDistanceMeters;

            if (snap)
            {
                TeleportToTarget();
            }
        }

        /// <summary>Avanza la interpolacion exponencial hacia la ultima pose objetivo.</summary>
        public void StepInterpolation(float deltaTime)
        {
            if (!HasReceivedPose)
            {
                return;
            }

            float dt = Mathf.Max(0f, deltaTime);
            float alpha = 1f - Mathf.Exp(-dt / DefaultSmoothingSeconds);

            Vector3 currentPosition = _bus != null ? _bus.transform.position : transform.position;
            Quaternion currentRotation = _bus != null ? _bus.transform.rotation : transform.rotation;
            Vector3 nextPosition = Vector3.Lerp(currentPosition, TargetPosition, alpha);
            Quaternion nextRotation = Quaternion.Slerp(currentRotation, TargetRotation, alpha);

            Rigidbody rigidbody = _bus != null ? _bus.Rigidbody : null;
            if (rigidbody != null && Application.isPlaying)
            {
                rigidbody.MovePosition(nextPosition);
                rigidbody.MoveRotation(nextRotation);
                return;
            }

            transform.SetPositionAndRotation(nextPosition, nextRotation);
        }

        private void TeleportToTarget()
        {
            Transform target = _bus != null ? _bus.transform : transform;
            Rigidbody rigidbody = _bus != null ? _bus.Rigidbody : null;

            if (rigidbody != null)
            {
                rigidbody.position = TargetPosition;
                rigidbody.rotation = TargetRotation;
                rigidbody.linearVelocity = Vector3.zero;
                rigidbody.angularVelocity = Vector3.zero;
            }

            target.SetPositionAndRotation(TargetPosition, TargetRotation);
        }
    }
}
