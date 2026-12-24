using FishNet.Object;
using CouchGuys.Player;
using UnityEngine;

namespace CouchGuys.Gameplay.Weapons
{
    [RequireComponent(typeof(NetworkObject), typeof(PlayerWeaponController), typeof(ReticleTargetDetector))]
    [DisallowMultipleComponent]
    public sealed class WeaponReticleController : MonoBehaviour
    {
        [SerializeField] private WeaponReticleView m_reticlePrefab;
        [SerializeField, Min(1f)] private float m_colourResponse = 18f;

        private NetworkObject m_networkObject;
        private PlayerWeaponController m_weapons;
        private PlayerTruckInteractor m_truck;
        private PlayerHoverboardInteractor m_hoverboard;
        private ReticleTargetDetector m_targetDetector;
        private WeaponReticleView m_view;
        private ReticleSettings m_settings;
        private Color m_displayColour = Color.white;
        private float m_expansion;
        private float m_expansionTarget;
        private bool m_bound;
        private Camera m_camera;

        private void Awake()
        {
            m_networkObject = GetComponent<NetworkObject>();
            m_weapons = GetComponent<PlayerWeaponController>();
            m_truck = GetComponent<PlayerTruckInteractor>();
            m_hoverboard = GetComponent<PlayerHoverboardInteractor>();
            m_targetDetector = GetComponent<ReticleTargetDetector>();
            m_camera = GetComponentInChildren<Camera>(true);
        }

        private void LateUpdate()
        {
            if (m_networkObject == null || !m_networkObject.IsOwner) return;
            if (!m_bound) Bind();
            ReticleSettings settings = m_weapons.CurrentReticleSettings;
            var board = m_hoverboard != null ? m_hoverboard.CurrentBoard : null;
            if (board != null)
                settings = board.CanShoot ? board.WeaponSettings.WeaponReticle : null;
            else if (m_truck != null && m_truck.CurrentPatrol != null)
                settings = m_weapons.AssaultRifleReticleSettings;
            else if (m_truck != null && m_truck.CurrentTruck != null)
                settings = m_truck.IsDriver ? null : m_weapons.AssaultRifleReticleSettings;
            if (settings != m_settings) SetSettings(settings);
            if (m_view == null || m_settings == null) return;

            m_view.SetAimScreenPoint(board != null && m_camera != null ? m_camera.WorldToScreenPoint(board.WeaponAimPoint) : (Vector3?)null);
            ReticleTargetType target = board == null && m_targetDetector != null
                ? m_targetDetector.Detect(m_weapons.CurrentWeaponRange)
                : ReticleTargetType.Neutral;
            Color targetColour = target switch
            {
                ReticleTargetType.Enemy => m_settings.EnemyColour,
                ReticleTargetType.Teammate => m_settings.TeammateColour,
                _ => m_settings.NormalColour
            };
            m_displayColour = Color.Lerp(m_displayColour, targetColour,
                1f - Mathf.Exp(-m_colourResponse * Time.unscaledDeltaTime));

            m_expansionTarget = Mathf.MoveTowards(m_expansionTarget, 0f,
                m_settings.RecoverySpeed * Time.unscaledDeltaTime);
            m_expansion = Mathf.MoveTowards(m_expansion, m_expansionTarget,
                m_settings.ExpansionSpeed * Time.unscaledDeltaTime);
            float maximum = Mathf.Max(0.01f, m_settings.ShootingExpansion *
                m_settings.MaximumSustainedMultiplier);
            float normalized = Mathf.Clamp01(m_expansion / maximum);
            float curvedExpansion = m_settings.ExpansionCurve.Evaluate(normalized) * maximum;
            m_view.UpdatePresentation(curvedExpansion, m_displayColour);
        }

        private void Bind()
        {
            m_bound = true;
            m_weapons.LocalShotFired += OnShotFired;
            m_weapons.LocalHitConfirmed += OnHitConfirmed;
            m_weapons.LocalDamageDealt += OnDamage;
            if (m_hoverboard != null) m_hoverboard.LocalBoardShotFired += OnBoardShotFired;
            if (m_reticlePrefab != null)
            {
                m_view = Instantiate(m_reticlePrefab);
                m_view.name = "LocalWeaponReticle";
            }
            SetSettings(m_weapons.CurrentReticleSettings);
        }

        private void SetSettings(ReticleSettings settings)
        {
            m_settings = settings;
            m_expansion = 0f;
            m_expansionTarget = 0f;
            m_displayColour = settings != null ? settings.NormalColour : Color.white;
            if (m_view != null) m_view.SetSettings(settings);
        }

        private void OnShotFired(PlayerWeaponType weapon)
        {
            if (m_settings == null) return;
            if (m_settings.SustainedFireExpansion)
            {
                float maximum = m_settings.ShootingExpansion * m_settings.MaximumSustainedMultiplier;
                m_expansionTarget = Mathf.Min(maximum,
                    Mathf.Max(m_settings.ShootingExpansion, m_expansionTarget + m_settings.ShootingExpansion * 0.55f));
            }
            else
            {
                m_expansionTarget = Mathf.Max(m_expansionTarget, m_settings.ShootingExpansion);
            }
        }

        private void OnBoardShotFired() => OnShotFired(PlayerWeaponType.Shotgun);

        private void OnDamage(int id, Vector3 point, float damage, bool lethal, PlayerWeaponType weapon)
        {
            if (m_networkObject.IsOwner && m_view != null) m_view.ShowDamage(id, point, damage, lethal, m_camera, weapon);
        }

        private void OnHitConfirmed(bool elimination) => m_view?.PlayHitMarker(elimination);

        private void OnDestroy()
        {
            if (m_hoverboard != null) m_hoverboard.LocalBoardShotFired -= OnBoardShotFired;
            if (m_weapons != null)
            {
                m_weapons.LocalShotFired -= OnShotFired;
                m_weapons.LocalHitConfirmed -= OnHitConfirmed;
                m_weapons.LocalDamageDealt -= OnDamage;
            }
            if (m_view != null) Destroy(m_view.gameObject);
        }
    }
}
