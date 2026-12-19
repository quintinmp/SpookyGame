using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

public class ShootingGallery : MonoBehaviour
{
    [SerializeField] private Transform targetsRoot;      // every Breakable under here is a target
    [SerializeField] private AmmoType gunType = AmmoType.Pistol;   // which player gun the booth uses
    [SerializeField] private int defaultPoints = 1;      // targets without a GalleryTarget
    [SerializeField] private float roundTime = 30f;      // 0 = no timer (round ends only when all targets are down)
    [SerializeField] private int countdownSeconds = 3;
    [SerializeField] private float endDelay = 0.5f;      // lets the last break play out

    [SerializeField] private UnityEvent onRoundStarted;
    [SerializeField] private UnityEvent onRoundEnded;

    private readonly Dictionary<Breakable, int> _targets = new Dictionary<Breakable, int>();
    private bool _running;   // countdown through end
    private bool _live;      // hits count
    private int _score, _hits, _maxScore;
    private GunShoot _gun;
    private WeaponEquip _weapons;
    private StarterAssets.FirstPersonController _controller;

    public bool IsRunning => _running;

    private void Awake()
    {
        foreach (Breakable b in targetsRoot.GetComponentsInChildren<Breakable>(true))
        {
            int points = b.TryGetComponent(out GalleryTarget t) ? t.Points : defaultPoints;
            _targets[b] = points;
            _maxScore += points;
            b.Broken += OnTargetBroken;
        }
    }

    private void OnDestroy()
    {
        foreach (Breakable b in _targets.Keys)
            if (b != null) b.Broken -= OnTargetBroken;
    }

    public void TryStartRound()
    {
        if (_running) return;
        if (!FindPlayer()) { Debug.LogWarning($"[Gallery] Missing player, WeaponEquip or {gunType} gun"); return; }
        if (_weapons.Current.IsReloading) { Debug.Log("[Gallery] Finish reloading first"); return; }
        if (_gun.IsJammed) { Debug.Log("[Gallery] Clear the jam first"); return; }

        StartCoroutine(Round());
    }

    [ContextMenu("Start Round")]
    private void StartRoundDebug() => TryStartRound();

    private IEnumerator Round()
    {
        _running = true;
        ResetTargets();

        _controller.MovementLocked = true;
        _weapons.ForceGun(_gun);
        if (FlashlightToggle.Instance != null) FlashlightToggle.Instance.ForceOff();
        onRoundStarted?.Invoke();

        // wait for the forced gun to actually be up before gallery mode
        yield return new WaitUntil(() => _weapons.IsEquipped && _weapons.Current == _gun);
        _gun.BeginGallery();

        for (int i = countdownSeconds; i > 0; i--)
        {
            Debug.Log($"[Gallery] {i}...");
            yield return new WaitForSeconds(1f);
        }

        ResetTargets();   // anything shot during the countdown comes back
        _score = 0;
        _hits = 0;
        _live = true;
        Debug.Log("[Gallery] GO");

        float timeLeft = roundTime;
        while (_hits < _targets.Count)
        {
            if (roundTime > 0f)
            {
                timeLeft -= Time.deltaTime;
                if (timeLeft <= 0f) break;
            }
            yield return null;
        }

        _live = false;
        yield return new WaitForSeconds(endDelay);

        _gun.EndGallery();
        _weapons.ReleaseForcedGun();
        if (FlashlightToggle.Instance != null) FlashlightToggle.Instance.ReleaseForceOff();
        _controller.MovementLocked = false;
        onRoundEnded?.Invoke();

        float percent = _maxScore > 0 ? (float)_score / _maxScore * 100f : 0f;
        Debug.Log($"[Gallery] Done. Score {_score}/{_maxScore} ({percent:0}%), hits {_hits}/{_targets.Count}");

        _running = false;
    }

    private void ResetTargets()
    {
        foreach (Breakable b in _targets.Keys)
            b.ResetBreakable();
    }

    private void OnTargetBroken(Breakable b)
    {
        if (!_live) return;
        _hits++;
        _score += _targets[b];
    }
    private GunShoot FindGun()
    {
        if (_gun != null) return _gun;

        foreach (GunShoot g in FindObjectsByType<GunShoot>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (g.AmmoType == gunType)
            {
                _gun = g;
                break;
            }
        }
        return _gun;
    }
    private bool FindPlayer()
    {
        if (_weapons == null) _weapons = FindFirstObjectByType<WeaponEquip>(FindObjectsInactive.Include);
        if (_controller == null) _controller = FindFirstObjectByType<StarterAssets.FirstPersonController>();

        if (_gun == null && _weapons != null)
            foreach (GunShoot g in _weapons.Guns)
                if (g.AmmoType == gunType) { _gun = g; break; }

        return _weapons != null && _controller != null && _gun != null;
    }
}