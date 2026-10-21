using UnityEngine;
using EvaVr.Combat;

namespace EvaVr.Player
{
    /// <summary>
    /// Drives MechHealth.AtFieldActive from a block input. In editor this is a held key;
    /// on the real rig, wire editorBlockKey's check to whatever the haptic vest/controller SDK
    /// reports for "guard raised" (e.g. a bHaptics glove gesture or a rig button).
    /// </summary>
    public class AtFieldController : MonoBehaviour
    {
        [SerializeField] private MechHealth mechHealth;
        [SerializeField] private KeyCode editorBlockKey = KeyCode.Mouse1;

        private void Update()
        {
            mechHealth.AtFieldActive = Input.GetKey(editorBlockKey);
        }
    }
}
