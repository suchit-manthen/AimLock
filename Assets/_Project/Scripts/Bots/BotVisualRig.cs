using UnityEngine;

namespace AimLock.Bots
{
    /// <summary>
    /// Drives the articulated joint hierarchy exported from Blender (AimLock_TrainingBot.glb):
    ///   - Exact 1.80m standing crown <-> 1.40m crouching crown (77.6% height)
    ///   - Exact 0.27s crouch transition duration
    ///   - Combat-ready arm posture and subtle stride leg swing during peeking
    ///   - Automatic visual fallback if a mesh child wasn't imported yet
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

        // Cached rest local rotations so Blender glTF coordinate transforms stay exact
        private Quaternion _hipsBaseRot, _spineBaseRot, _chestBaseRot, _headBaseRot;
        private Quaternion _shLBaseRot, _shRBaseRot, _elLBaseRot, _elRBaseRot;
        private Quaternion _thLBaseRot, _thRBaseRot, _knLBaseRot, _knRBaseRot, _ftLBaseRot, _ftRBaseRot;
        private Vector3 _hipsBasePos;

        private bool _jointsFound;
        private Transform _fallbackRoot;
        private Transform _headAnchor;
        private Transform _chestAnchor;
        private Transform _shoulderLAnchor;
        private Transform _shoulderRAnchor;

        public Transform HeadAnchor => _headAnchor != null ? _headAnchor : transform;
        public Transform ChestAnchor => _chestAnchor != null ? _chestAnchor : transform;
        public Transform ShoulderLAnchor => _shoulderLAnchor != null ? _shoulderLAnchor : transform;
        public Transform ShoulderRAnchor => _shoulderRAnchor != null ? _shoulderRAnchor : transform;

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
            }
            else
            {
                _fallbackRoot = modelRoot;
            }
        }

        /// <summary>
        /// Applies crouch blend [0..1] (1.80m -> ~1.40m keeping feet flat at Y=0),
        /// tactical combat arms, and subtle lateral leg stride animation.
        /// </summary>
        public void ApplyPose(float crouch01, float speedFraction, float stridePhase)
        {
            float c = Mathf.Clamp01(crouch01);

            if (!_jointsFound)
            {
                if (_fallbackRoot != null)
                {
                    float scaleY = Mathf.Lerp(1.0f, 0.776f, c);
                    _fallbackRoot.localScale = new Vector3(1f, scaleY, 1f);
                }
                return;
            }

            // Unity Y-up, facing +Z: negative X rotation pitches top backward / front leg forward!
            // Sign is mirrored cleanly compared to Blender Z-up/-Y forward.
            float thDeg = -70f * c;
            float knDeg = 114f * c;
            float ftDeg = -(thDeg + knDeg);

            float strideAmt = Mathf.Clamp01(speedFraction) * (1f - c * 0.55f);
            float swingL = Mathf.Sin(stridePhase) * 20f * strideAmt;
            float swingR = -swingL;

            float thRad = Mathf.Abs(thDeg) * Mathf.Deg2Rad;
            float shinWorldRad = Mathf.Abs(thDeg + knDeg) * Mathf.Deg2Rad;
            float hipY = 0.115f + LThigh * Mathf.Cos(thRad) + LShin * Mathf.Cos(shinWorldRad) + 0.025f;
            float standHipY = _hipsBasePos.y > 0.1f ? _hipsBasePos.y : HipYBase;

            // Subtle walking bounce when swinging fast
            float walkBob = Mathf.Abs(Mathf.Cos(stridePhase)) * 0.028f * strideAmt;
            _hips.localPosition = new Vector3(_hipsBasePos.x, Mathf.Lerp(standHipY, hipY, c) + walkBob, _hipsBasePos.z);

            _thL.localRotation = _thLBaseRot * Quaternion.Euler(thDeg + swingL, 0f, 0f);
            _thR.localRotation = _thRBaseRot * Quaternion.Euler(thDeg + swingR, 0f, 0f);
            _knL.localRotation = _knLBaseRot * Quaternion.Euler(knDeg + Mathf.Max(0f, -swingL) * 0.5f, 0f, 0f);
            _knR.localRotation = _knRBaseRot * Quaternion.Euler(knDeg + Mathf.Max(0f, -swingR) * 0.5f, 0f, 0f);
            _ftL.localRotation = _ftLBaseRot * Quaternion.Euler(ftDeg, 0f, 0f);
            _ftR.localRotation = _ftRBaseRot * Quaternion.Euler(ftDeg, 0f, 0f);

            // Slight forward lean while crouching or swinging fast (like clay render reference!)
            float lean = 16f * c + 5f * strideAmt;
            if (_spine != null) _spine.localRotation = _spineBaseRot * Quaternion.Euler(lean, 0f, 0f);
            if (_chest != null) _chest.localRotation = _chestBaseRot * Quaternion.Euler(6f * c, 0f, 0f);
            _head.localRotation = _headBaseRot * Quaternion.Euler(-(lean + 6f * c), 0f, 0f);

            // Arms raised in tactical rifle-ready stance
            float armRaise = -44f - 6f * c;
            float elBend = -68f - 8f * c;
            if (_shL != null) _shL.localRotation = _shLBaseRot * Quaternion.Euler(armRaise, 0f, 12f);
            if (_shR != null) _shR.localRotation = _shRBaseRot * Quaternion.Euler(armRaise, 0f, -12f);
            if (_elL != null) _elL.localRotation = _elLBaseRot * Quaternion.Euler(elBend, 0f, 0f);
            if (_elR != null) _elR.localRotation = _elRBaseRot * Quaternion.Euler(elBend, 0f, 0f);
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
