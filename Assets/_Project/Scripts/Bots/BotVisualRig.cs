using UnityEngine;

namespace AimLock.Bots
{
    /// <summary>
    /// Procedural Biomechanical Locomotion Rig for AimLock_TrainingBot.glb (verified identity rest rotations):
    ///   - Splits LOWER BODY (hips/legs rotate up to ±68° toward travel vector, like real Valorant Ferrari/Wide swings!)
    ///     from UPPER BODY (spine/chest/head counter-twist smoothly to stay locked onto the player!)
    ///   - Zero-slip athletic running stride driven by actual meters traveled (1.90m full L+R cycle)
    ///   - Full thigh reach + trailing knee curl + heel-strike/toe-off ankle articulation + pelvis bounce
    ///   - Momentum torso banking, counter-strafe brake whip, breathing idle, bladed combat stance, crouch knee splay
    ///   - Mid-air tucked jump pose + landing impact absorb
    ///   - Asymmetric two-handed rifle hold + lightweight procedural rifle prop with real MuzzleTip!
    /// Exact standardized heights preserved: 1.80m standing crown <-> 1.40m crouching crown (0.27s transition).
    /// </summary>
    public sealed class BotVisualRig : MonoBehaviour
    {
        private const float LThigh = 0.405f;
        private const float LShin = 0.385f;
        private const float HipYBase = 0.930f;

        private Transform _hips;
        private Transform _spine;
        private Transform _chest;
        private Transform _head;
        private Transform _shL, _shR;
        private Transform _elL, _elR;
        private Transform _thL, _thR;
        private Transform _knL, _knR;
        private Transform _ftL, _ftR;

        private Quaternion _hipsBaseRot, _spineBaseRot, _chestBaseRot, _headBaseRot;
        private Quaternion _shLBaseRot, _shRBaseRot, _elLBaseRot, _elRBaseRot;
        private Quaternion _thLBaseRot, _thRBaseRot, _knLBaseRot, _knRBaseRot, _ftLBaseRot, _ftRBaseRot;
        private Vector3 _hipsBasePos;

        // Smoothed dynamic spring states (gives real human mass, whip & inertia!)
        private float _hipYawDeg = -22f;
        private float _upperLagYawDeg = -22f;
        private float _runWeight;
        private float _leanPitchDeg;
        private float _leanRollDeg;
        private float _brakeDip;
        private float _landSquash;
        private float _recoilKick;
        private float _airWeight;
        private float _breathPhase;
        private float _lastStrideDirSign = 1f;

        // Visual procedural rifle attached to Chest (non-collider layer!)
        private Transform _riflePivot;
        private Transform _muzzleTip;

        private bool _jointsFound;
        private Transform _fallbackRoot;
        private Transform _headAnchor;
        private Transform _chestAnchor;
        private Transform _shoulderLAnchor;
        private Transform _shoulderRAnchor;

        public Transform HeadAnchor { get { EnsureBound(); return _headAnchor != null ? _headAnchor : transform; } }
        public Transform ChestAnchor { get { EnsureBound(); return _chestAnchor != null ? _chestAnchor : transform; } }
        public Transform ShoulderLAnchor { get { EnsureBound(); return _shoulderLAnchor != null ? _shoulderLAnchor : transform; } }
        public Transform ShoulderRAnchor { get { EnsureBound(); return _shoulderRAnchor != null ? _shoulderRAnchor : transform; } }
        public Transform MuzzleTip { get { EnsureBound(); return _muzzleTip; } }
        public float CurrentHipYawDeg => _hipYawDeg;

        private void Awake()
        {
            EnsureBound();
        }

        private void EnsureBound()
        {
            if (!_jointsFound)
            {
                BindHierarchy(transform);
            }
        }

        public void BindHierarchy(Transform modelRoot)
        {
            if (modelRoot == null) return;

            _hips = FindChildRecursive(modelRoot, "Hips");
            _spine = FindChildRecursive(modelRoot, "Spine");
            _chest = FindChildRecursive(modelRoot, "Chest");
            _head = FindChildRecursive(modelRoot, "Head");
            _shL = FindChildRecursive(modelRoot, "Shoulder_L");
            _shR = FindChildRecursive(modelRoot, "Shoulder_R");
            _elL = FindChildRecursive(modelRoot, "Elbow_L");
            _elR = FindChildRecursive(modelRoot, "Elbow_R");
            _thL = FindChildRecursive(modelRoot, "Thigh_L");
            _thR = FindChildRecursive(modelRoot, "Thigh_R");
            _knL = FindChildRecursive(modelRoot, "Knee_L");
            _knR = FindChildRecursive(modelRoot, "Knee_R");
            _ftL = FindChildRecursive(modelRoot, "Foot_L");
            _ftR = FindChildRecursive(modelRoot, "Foot_R");

            _jointsFound = _hips != null && _head != null && _thL != null && _knL != null && _ftL != null;

            if (_jointsFound)
            {
                _hipsBasePos = _hips.localPosition;
                _hipsBaseRot = _hips.localRotation;
                if (_spine != null) _spineBaseRot = _spine.localRotation;
                if (_chest != null) _chestBaseRot = _chest.localRotation;
                _headBaseRot = _head.localRotation;
                if (_shL != null) _shLBaseRot = _shL.localRotation;
                if (_shR != null) _shRBaseRot = _shR.localRotation;
                if (_elL != null) _elLBaseRot = _elL.localRotation;
                if (_elR != null) _elRBaseRot = _elR.localRotation;
                _thLBaseRot = _thL.localRotation;
                _thRBaseRot = _thR.localRotation;
                _knLBaseRot = _knL.localRotation;
                _knRBaseRot = _knR.localRotation;
                _ftLBaseRot = _ftL.localRotation;
                _ftRBaseRot = _ftR.localRotation;

                _headAnchor = _head;
                _chestAnchor = _chest != null ? _chest : _hips;
                _shoulderLAnchor = _shL != null ? _shL : _chestAnchor;
                _shoulderRAnchor = _shR != null ? _shR : _chestAnchor;

                EnsureBotRifleProp();
            }
            else
            {
                _fallbackRoot = modelRoot;
            }
        }

        public void ResetMotionState()
        {
            EnsureBound();
            _hipYawDeg = -22f;
            _upperLagYawDeg = -22f;
            _runWeight = 0f;
            _leanPitchDeg = 0f;
            _leanRollDeg = 0f;
            _brakeDip = 0f;
            _landSquash = 0f;
            _recoilKick = 0f;
            _airWeight = 0f;
            _breathPhase = 0f;
            _lastStrideDirSign = 1f;
        }

        public void NotifyShotFired()
        {
            _recoilKick = 1.0f;
        }

        public void NotifyLanded()
        {
            _landSquash = 1.0f;
        }

        /// <summary>Backwards-compatible simple pose entry point.</summary>
        public void ApplyPose(float crouch01, float speedFraction, float stridePhase)
        {
            ApplyDynamicPose(
                crouch01: crouch01,
                localVelocity: new Vector3(speedFraction * 5.4f, 0f, 0f),
                localAccel: Vector3.zero,
                maxRunSpeed: 5.4f,
                stridePhase: stridePhase,
                isAirborne: false,
                airProgress01: 0f,
                isStopping: false,
                dt: 1f / 60f);
        }

        /// <summary>
        /// Drives authentic tactical movement pose directly from local velocity, acceleration, crouch &amp; air state.
        /// Unity Y-up left-handed bot axes: +X Right, +Y Up, +Z Forward (facing player).
        ///   - Negative X rot on hanging limbs (Thigh/UpperArm) swings FORWARD (+Z)
        ///   - Positive X rot on Knee bends shin BACKWARD (-Z)
        ///   - Positive X rot on Spine/Chest leans FORWARD (+Z)
        ///   - Positive Y rot yaws toward RIGHT (+X); Positive Z rot tilts top toward LEFT (-X)
        /// </summary>
        public void ApplyDynamicPose(
            float crouch01,
            Vector3 localVelocity,
            Vector3 localAccel,
            float maxRunSpeed,
            float stridePhase,
            bool isAirborne,
            float airProgress01,
            bool isStopping,
            float dt)
        {
            float cLin = Mathf.Clamp01(crouch01);
            // Smooth ease-out-heavy crouch profile (drops fast like a real player hitting Ctrl, settles smoothly!)
            float c = 1f - Mathf.Pow(1f - cLin, 1.75f);

            EnsureBound();
            if (!_jointsFound)
            {
                if (_fallbackRoot != null)
                {
                    float scaleY = Mathf.Lerp(1.0f, 0.776f, c);
                    _fallbackRoot.localScale = new Vector3(1f, scaleY, 1f);
                }
                return;
            }

            dt = Mathf.Clamp(dt, 0.0001f, 0.05f);
            _breathPhase += dt * 2.1f;

            float vx = localVelocity.x;
            float vz = localVelocity.z;
            float horizSpd = Mathf.Sqrt(vx * vx + vz * vz);
            float refSpd = Mathf.Max(2.5f, maxRunSpeed);
            float spdFrac = Mathf.Clamp01(horizSpd / refSpd);

            // Smooth spring decay for recoil, brake dip, landing squash
            _recoilKick = Mathf.MoveTowards(_recoilKick, 0f, dt * 8.5f);
            _landSquash = Mathf.MoveTowards(_landSquash, 0f, dt * 5.2f);
            float targetBrakeDip = (isStopping && horizSpd > 0.6f) ? Mathf.Clamp01(Mathf.Abs(localAccel.x) / 36f) : 0f;
            _brakeDip = Mathf.Lerp(_brakeDip, targetBrakeDip, 1f - Mathf.Exp(-dt * 18f));
            _airWeight = Mathf.Lerp(_airWeight, isAirborne ? 1f : 0f, 1f - Mathf.Exp(-dt * 20f));
            _runWeight = Mathf.Lerp(_runWeight, isAirborne ? 0.15f : spdFrac, 1f - Mathf.Exp(-dt * 16f));

            // --- 1. LOWER / UPPER BODY YAW SPLIT (The #1 Valorant look!) ---
            // Idle: bladed ~22° left-shoulder-forward combat stance (matches Reyna in ref video!).
            // Moving right (+vx): hips twist RIGHT (+62°) running laterally!
            // Moving left (-vx): hips twist LEFT (-62°) running laterally!
            float targetHipYaw = -22f;
            if (horizSpd > 0.35f)
            {
                float moveAngleDeg = Mathf.Atan2(vx, Mathf.Abs(vz) + 0.001f) * Mathf.Rad2Deg;
                // Keep hips within realistic combat strafe range (±66°) so chest counter-twist stays natural!
                float strafeYaw = Mathf.Clamp(moveAngleDeg * 0.78f, -66f, 66f);
                // If running mainly backward (vz < 0), flip stride polarity smoothly
                if (vz < -0.5f && Mathf.Abs(vx) < 0.8f) strafeYaw = -22f;
                targetHipYaw = Mathf.Lerp(-22f, strafeYaw, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(horizSpd / 2.2f)));
                _lastStrideDirSign = (vz < -0.5f && Mathf.Abs(vx) < 0.8f) ? -1f : 1f;
            }
            // Fast hip snap on direction reversals; slightly slower upper-body chase for real human whip!
            _hipYawDeg = Mathf.Lerp(_hipYawDeg, targetHipYaw, 1f - Mathf.Exp(-dt * 17f));
            _upperLagYawDeg = Mathf.Lerp(_upperLagYawDeg, _hipYawDeg, 1f - Mathf.Exp(-dt * 11.5f));

            // --- 2. MOMENTUM LEAN & BRAKE WHIP ---
            float targetRoll = Mathf.Clamp(-localVelocity.x * 1.45f - localAccel.x * 0.22f, -11.5f, 11.5f);
            float targetPitch = Mathf.Clamp(spdFrac * 9.5f + Mathf.Abs(localAccel.x) * 0.08f, 0f, 14f);
            _leanRollDeg = Mathf.Lerp(_leanRollDeg, targetRoll, 1f - Mathf.Exp(-dt * 13f));
            _leanPitchDeg = Mathf.Lerp(_leanPitchDeg, targetPitch, 1f - Mathf.Exp(-dt * 13f));

            // --- 3. FULL-STRIDE ATHLETIC LEG KINEMATICS (ZERO ICE-SKATING!) ---
            float standHipY = _hipsBasePos.y > 0.1f ? _hipsBasePos.y : HipYBase;

            // Idle staggered bladed stance (soft athletic knees, NOT locked straight robot legs!)
            float idleThL = -10f, idleKnL = 16f, idleFtL = -6f;
            float idleThR =   6f, idleKnR = 14f, idleFtR = -20f;

            // Running cycle (matches Yoru ferrari_2.jpg frames 2-7!):
            // Lead leg reaches forward (-50° thigh, +28..45° knee), trailing leg kicks back (+38° thigh, +82° curl!)
            float rw = _runWeight * (1f - c * 0.55f);
            float ph = stridePhase * _lastStrideDirSign;
            float sL = Mathf.Sin(ph);
            float sR = -sL;
            float cL = Mathf.Cos(ph);
            float cR = -cL;

            // Thigh swing forward/back (asymmetric sprint envelope: longer forward reach!)
            float runThL = (sL > 0f ? -50f * sL : -38f * sL);
            float runThR = (sR > 0f ? -50f * sR : -38f * sR);

            // Knee bends deeply during trailing kick/recovery (+80°), softer during front contact (+24°)
            float kickCurlL = Mathf.Clamp01(-sL * 0.7f + Mathf.Max(0f, -cL) * 0.6f);
            float kickCurlR = Mathf.Clamp01(-sR * 0.7f + Mathf.Max(0f, -cR) * 0.6f);
            float runKnL = Mathf.Lerp(16f, 84f, kickCurlL) + Mathf.Max(0f, sL) * 24f;
            float runKnR = Mathf.Lerp(16f, 84f, kickCurlR) + Mathf.Max(0f, sR) * 24f;

            // Ankle articulation: heel-strike tilt up at forward reach, toe-off push behind!
            float runFtL = Mathf.Clamp(-(runThL + runKnL) * 0.85f + Mathf.Clamp01(-sL) * 24f - Mathf.Clamp01(sL) * 14f, -45f, 45f);
            float runFtR = Mathf.Clamp(-(runThR + runKnR) * 0.85f + Mathf.Clamp01(-sR) * 24f - Mathf.Clamp01(sR) * 14f, -45f, 45f);

            // Blend Idle -> Run
            float thL = Mathf.Lerp(idleThL, runThL, rw);
            float thR = Mathf.Lerp(idleThR, runThR, rw);
            float knL = Mathf.Lerp(idleKnL, runKnL, rw);
            float knR = Mathf.Lerp(idleKnR, runKnR, rw);
            float ftL = Mathf.Lerp(idleFtL, runFtL, rw);
            float ftR = Mathf.Lerp(idleFtR, runFtR, rw);

            // Blend in EXACT 1.80m -> 1.40m Crouch IK + athletic outward knee splay!
            float crTh = -68f;
            float crKn = 112f;
            float crFt = -(crTh + crKn); // Keeps soles flat on Y = 0!
            float crouchWalkStride = c * _runWeight * 16f;
            thL = Mathf.Lerp(thL, crTh - sL * crouchWalkStride, c);
            thR = Mathf.Lerp(thR, crTh - sR * crouchWalkStride, c);
            knL = Mathf.Lerp(knL, crKn + Mathf.Max(0f, -sL) * crouchWalkStride * 0.6f, c);
            knR = Mathf.Lerp(knR, crKn + Mathf.Max(0f, -sR) * crouchWalkStride * 0.6f, c);
            ftL = Mathf.Lerp(ftL, crFt, c);
            ftR = Mathf.Lerp(ftR, crFt, c);

            // Blend in Jump Spot mid-air athletic leg tuck!
            if (_airWeight > 0.01f)
            {
                float tuckWave = Mathf.Sin(Mathf.Clamp01(airProgress01) * Mathf.PI);
                thL = Mathf.Lerp(thL, -52f - 14f * tuckWave, _airWeight);
                thR = Mathf.Lerp(thR, -32f - 10f * tuckWave, _airWeight);
                knL = Mathf.Lerp(knL, 88f + 16f * tuckWave, _airWeight);
                knR = Mathf.Lerp(knR, 76f + 14f * tuckWave, _airWeight);
                ftL = Mathf.Lerp(ftL, 18f, _airWeight);
                ftR = Mathf.Lerp(ftR, 26f, _airWeight);
            }

            // Landing squash + brake dip knee bend
            float extraKneeDip = _landSquash * 22f + _brakeDip * 14f;
            thL -= extraKneeDip * 0.6f;
            thR -= extraKneeDip * 0.6f;
            knL += extraKneeDip * 1.15f;
            knR += extraKneeDip * 1.15f;
            ftL -= extraKneeDip * 0.55f;
            ftR -= extraKneeDip * 0.55f;

            // Grounded hip elevation (keeps crown exact 1.80m stand / 1.40m crouch, dynamic run bounce!)
            float thRad = Mathf.Abs(crTh) * Mathf.Deg2Rad;
            float shinWorldRad = Mathf.Abs(crTh + crKn) * Mathf.Deg2Rad;
            float crouchHipY = 0.115f + LThigh * Mathf.Cos(thRad) + LShin * Mathf.Cos(shinWorldRad) + 0.025f;

            // Authentic double-frequency stride bob (lowest at wide split contact, highest at passing!)
            float strideBounce = -Mathf.Abs(sL) * 0.048f * rw;
            float dipOffset = -(_landSquash * 0.068f + _brakeDip * 0.038f);
            float breath = Mathf.Sin(_breathPhase) * 0.008f * (1f - rw);

            _hips.localPosition = new Vector3(
                _hipsBasePos.x,
                Mathf.Lerp(standHipY, crouchHipY, c) + strideBounce + dipOffset + breath,
                _hipsBasePos.z);

            // Hips yaw twists toward travel vector + tiny subtle athletic pelvic counter-sway
            float hipStrideYaw = sL * 6.5f * rw;
            _hips.localRotation = _hipsBaseRot * Quaternion.Euler(0f, _hipYawDeg + hipStrideYaw, -_leanRollDeg * 0.25f);

            // Wide athletic outward thigh splay (glTFast flips X -> Thigh_L is +X, Thigh_R is -X!)
            float splay = 11f * c + 2.5f;
            _thL.localRotation = _thLBaseRot * Quaternion.Euler(thL, 0f,  splay);
            _thR.localRotation = _thRBaseRot * Quaternion.Euler(thR, 0f, -splay);
            _knL.localRotation = _knLBaseRot * Quaternion.Euler(knL, 0f, 0f);
            _knR.localRotation = _knRBaseRot * Quaternion.Euler(knR, 0f, 0f);
            _ftL.localRotation = _ftLBaseRot * Quaternion.Euler(ftL, 0f, 0f);
            _ftR.localRotation = _ftRBaseRot * Quaternion.Euler(ftR, 0f, 0f);

            // --- 4. COUNTER-TWISTED SPINE / CHEST / HEAD (Visor & Rifle ALWAYS track player!) ---
            float counterYaw = -(_upperLagYawDeg + hipStrideYaw * 0.55f);
            float spinePitch = 13f * c + _leanPitchDeg * 0.58f + _landSquash * 8f - _recoilKick * 3.5f;
            float chestPitch = 6f * c + _leanPitchDeg * 0.42f - _recoilKick * 5.0f;
            float breathPitch = Mathf.Sin(_breathPhase) * 1.4f * (1f - rw);

            if (_spine != null)
            {
                _spine.localRotation = _spineBaseRot * Quaternion.Euler(spinePitch + breathPitch, counterYaw * 0.44f, _leanRollDeg * 0.55f);
            }
            if (_chest != null)
            {
                _chest.localRotation = _chestBaseRot * Quaternion.Euler(chestPitch, counterYaw * 0.56f, _leanRollDeg * 0.45f);
            }
            // Head stays dead-level looking straight at the player!
            float headYawRemain = -(_hipYawDeg + hipStrideYaw + counterYaw) * 0.85f;
            _head.localRotation = _headBaseRot * Quaternion.Euler(-(spinePitch + chestPitch + breathPitch * 0.5f) * 0.92f, headYawRemain, -_leanRollDeg * 0.55f);

            // --- 5. ASYMMETRIC TWO-HANDED RIFLE STANCE (FK-solved against glTFast X-flipped hierarchy!) ---
            // Right shoulder (-X) tucked holding pistol grip (-0.105, 1.30, 0.24).
            // Left shoulder (+X) reaching diagonally across chest cradling handguard (-0.105, 1.35, 0.44) within 7mm!
            float armBob = sR * 3.5f * rw;
            float airFlare = _airWeight * 8f;
            float recoilPitch = -_recoilKick * 9f;

            if (_shR != null) _shR.localRotation = _shRBaseRot * Quaternion.Euler(-22f - 4f * c + recoilPitch + armBob * 0.4f, 26f, 16f + airFlare * 0.5f);
            if (_elR != null) _elR.localRotation = _elRBaseRot * Quaternion.Euler(-110f - 4f * c + recoilPitch * 0.5f, 0f, 0f);

            if (_shL != null) _shL.localRotation = _shLBaseRot * Quaternion.Euler(-50f - 5f * c + recoilPitch + armBob * 0.4f, -15f, -40f - airFlare * 0.4f);
            if (_elL != null) _elL.localRotation = _elLBaseRot * Quaternion.Euler(-55f - 4f * c, 0f, 0f);

            if (_riflePivot != null)
            {
                _riflePivot.localRotation = Quaternion.Euler(-1f - _recoilKick * 7f, 0f, 0f);
                _riflePivot.localPosition = new Vector3(-0.105f, 0.095f, 0.29f - _recoilKick * 0.032f);
            }
        }

        private void EnsureBotRifleProp()
        {
            if (_chest == null || _riflePivot != null) return;
            var existing = _chest.Find("BotRifle_Prop");
            if (existing != null)
            {
                _riflePivot = existing;
                _muzzleTip = existing.Find("MuzzleTip");
                return;
            }

            // Sleek matte dark tactical rifle silhouette (visual-only, Ignore Raycast layer 2 -> NEVER alters hitboxes!)
            _riflePivot = new GameObject("BotRifle_Prop").transform;
            _riflePivot.SetParent(_chest, false);
            _riflePivot.localPosition = new Vector3(-0.105f, 0.095f, 0.29f);
            _riflePivot.localRotation = Quaternion.identity;

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null) urpLit = Shader.Find("Standard");
            Material bodyMat = new Material(urpLit) { color = new Color(0.11f, 0.13f, 0.16f, 1f) };
            bodyMat.SetFloat("_Smoothness", 0.35f);
            Material accentMat = new Material(urpLit) { color = new Color(0.24f, 0.27f, 0.32f, 1f) };
            accentMat.SetFloat("_Smoothness", 0.45f);

            AddVisualBox("Receiver",  new Vector3(0.055f, 0.072f, 0.40f), new Vector3(0f, 0.01f, 0.04f), bodyMat);
            AddVisualBox("Stock",     new Vector3(0.042f, 0.078f, 0.20f), new Vector3(0f, -0.01f, -0.22f), accentMat);
            AddVisualBox("Barrel",    new Vector3(0.024f, 0.024f, 0.30f), new Vector3(0f, 0.022f, 0.34f), accentMat);
            AddVisualBox("Mag",       new Vector3(0.032f, 0.120f, 0.058f), new Vector3(0f, -0.078f, 0.08f), bodyMat, Quaternion.Euler(14f, 0f, 0f));
            AddVisualBox("Optic",     new Vector3(0.030f, 0.032f, 0.085f), new Vector3(0f, 0.058f, 0.02f), accentMat);

            var tip = new GameObject("MuzzleTip").transform;
            tip.SetParent(_riflePivot, false);
            tip.localPosition = new Vector3(0f, 0.022f, 0.50f);
            _muzzleTip = tip;
        }

        private void AddVisualBox(string partName, Vector3 scale, Vector3 localPos, Material mat, Quaternion? localRot = null)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = partName;
            go.layer = 2; // Ignore Raycast (non-target visual layer!)
            go.transform.SetParent(_riflePivot, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            go.transform.localRotation = localRot ?? Quaternion.identity;
            var col = go.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying) Destroy(col);
                else DestroyImmediate(col);
            }
            go.GetComponent<Renderer>().sharedMaterial = mat;
        }

        private static Transform FindChildRecursive(Transform parent, string targetName)
        {
            if (parent.name == targetName) return parent;
            for (int i = 0; i < parent.childCount; i++)
            {
                Transform found = FindChildRecursive(parent.GetChild(i), targetName);
                if (found != null) return found;
            }
            return null;
        }
    }
}
