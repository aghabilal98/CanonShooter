using UnityEngine;

namespace CannonCity
{
    /// <summary>
    /// Turns a fighter's torso and head to where they aim with the humanoid IK built into the Animator (the base
    /// layer has its IK pass on), so the upper body aims while the legs keep running, and puts both hands on the gun
    /// (FighterView.HoldGun). This is the job Unity's Animation Rigging package would do here, without the package
    /// or its per-frame animation jobs on WebGL.
    /// </summary>
    [ExecuteAlways] // the editor's preview renders pose fighters without playing
    public sealed class FighterIK : MonoBehaviour
    {
        public FighterView view;
        private Animator _anim;

        private void Awake() => _anim = GetComponent<Animator>();

        private void OnAnimatorIK(int layer)
        {
            if (view == null || _anim == null || layer != 0) return;
            float w = view.AimWeight;
            if (w <= 0.001f) _anim.SetLookAtWeight(0f);
            else
            {
                // Mostly the spine and the head; the clamp keeps a look behind from twisting the neck round
                _anim.SetLookAtWeight(w, 0.55f, 0.9f, 0f, 0.55f);
                _anim.SetLookAtPosition(view.AimPoint);
            }
            view.HoldGun(_anim);
        }
    }
}
