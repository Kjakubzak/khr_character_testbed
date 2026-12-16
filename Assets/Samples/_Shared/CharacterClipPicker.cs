using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityGLTF.KhrCharacter;

namespace Samples.Shared
{
    /// <summary>
    /// A "Clip" dropdown for a loaded character's own animation clips (for example pubchar's <c>face_expression</c>
    /// and <c>dance</c>), played on the legacy <see cref="Animation"/> component the importer adds. Expression and
    /// reference-pose clips are left out: they are response curves and poses, not playback content. The first entry,
    /// "(as loaded)", leaves the host's auto-play as it is. Playing a clip is host behaviour, not something the
    /// KHR_character extensions ask for.
    ///
    /// In a demo with an <see cref="ExpressionController"/>, the controller's default Standalone ownership writes every
    /// expression-bound blendshape and joint each frame, so a clip's face would be overwritten. While a picked clip
    /// plays, the controller is switched to Integrated: an expression at zero writes nothing and the clip keeps the
    /// face, while an expression driven above zero still replaces the properties it covers. "(as loaded)" and
    /// "Stop clip" restore the controller's own mode.
    /// </summary>
    public static class CharacterClipPicker
    {
        public const string AsLoadedLabel = "(as loaded)";

        /// <summary>
        /// Appends the dropdown and a "Stop clip" button to <paramref name="ui"/>, or nothing when
        /// <paramref name="character"/> has no Animation component or no playback clips.
        /// <paramref name="sourcePath"/> is the file the character was loaded from (to find its expression clips).
        /// </summary>
        public static Dropdown Add(DemoUiBuilder ui, GameObject character, string sourcePath)
        {
            if (ui == null || character == null) return null;
            var animation = character.GetComponent<Animation>();
            if (animation == null) return null;

            var nonPlayback = CharacterLoader.ReadNonPlaybackClipNames(sourcePath);
            var states = new List<string>();
            foreach (AnimationState state in animation)
                if (state != null && state.clip != null && !nonPlayback.Contains(state.clip.name))
                    states.Add(state.name);
            if (states.Count == 0) return null;

            var controller = character.GetComponentInChildren<ExpressionController>();
            var hostMode = controller != null ? controller.OwnershipMode : ExpressionControllerOwnershipMode.Standalone;
            void RestoreHostMode()
            {
                if (controller != null) controller.OwnershipMode = hostMode;
            }

            var options = new List<string> { AsLoadedLabel };
            options.AddRange(states);
            var dropdown = ui.AddDropdown("Clip", options, i =>
            {
                if (i == 0) RestoreHostMode();
                if (animation == null || i <= 0 || i > states.Count) return;
                var state = animation[states[i - 1]];
                if (state == null) return;
                // A Clip off take may have unticked the component; picking a clip is an explicit request to play.
                animation.enabled = true;
                if (controller != null) controller.OwnershipMode = ExpressionControllerOwnershipMode.Integrated;
                state.wrapMode = WrapMode.Loop;
                animation.Play(state.name);
            });
            ui.AddButton("Stop clip", () =>
            {
                if (animation != null) animation.Stop();
                RestoreHostMode();
            });
            return dropdown;
        }
    }
}
