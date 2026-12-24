using KhrCharacterDebug;
using UnityGLTF;
using UnityGLTF.KhrCharacter;

namespace Samples.Shared.SemanticDebug
{
    /// <summary>
    /// The sample loader's source record on an imported root: the debug core's <see cref="KhrSourceJson"/> plus the
    /// host policy and import-plugin flags <see cref="CharacterLoader"/> used, which the POLICY column shows.
    /// </summary>
    public class LoadedSourceTag : KhrSourceJson
    {
        public CharacterExpressionHostPolicy HostPolicy { get; private set; }

        public static bool FailAttachForTests = false;

        /// <summary>
        /// <see cref="Attach"/> for the loader: the tag only feeds the Debug views, so a failure is logged as a
        /// warning and the load goes on.
        /// </summary>
        public static void TryAttach(UnityEngine.GameObject root, string path, byte[] bytes,
            CharacterExpressionHostPolicy hostPolicy, PolicyFacts policy)
        {
            try
            {
                if (FailAttachForTests) throw new System.InvalidOperationException("FailAttachForTests");
                Attach(root, path, bytes, hostPolicy, policy);
            }
            catch (System.Exception e)
            {
                UnityEngine.Debug.LogWarning($"Semantic debug source tag not attached ({e.GetType().Name}); the character loaded without it.");
            }
        }

        /// <summary>
        /// Records the source on <paramref name="root"/>; <paramref name="policy"/> comes from <see cref="ReadPolicy"/>
        /// at load start. A source component the app already added is reused (only one is allowed per object).
        /// </summary>
        public static KhrSourceJson Attach(UnityEngine.GameObject root, string path, byte[] bytes,
            CharacterExpressionHostPolicy hostPolicy, PolicyFacts policy)
        {
            if (root == null) return null;
            var source = root.GetComponent<KhrSourceJson>();
            if (source == null) source = root.AddComponent<LoadedSourceTag>();
            if (bytes != null) source.SetSourceBytes(bytes);
            else source.SetSourcePath(path);
            if (source is LoadedSourceTag tag) tag.HostPolicy = hostPolicy;
            source.Policy = policy;
            source.Credit = SampleCredits.CharacterCredit(source.FileName);
            return source;
        }

        /// <summary>The import choices in effect now; read right after <see cref="CharacterLoader.EnableImportPlugin"/>.</summary>
        public static PolicyFacts ReadPolicy(CharacterExpressionHostPolicy policy, bool fromBytes)
        {
            var facts = new PolicyFacts { HostPolicy = policy.ToString(), FromBytes = fromBytes };
            var settings = GLTFSettings.GetOrCreateSettings();
            if (settings?.ImportPlugins == null) return facts;
            foreach (var plugin in settings.ImportPlugins)
                if (plugin is KhrCharacterImportPlugin import)
                {
                    facts.Rig = import.Rig.ToString();
                    facts.CreateExpressionController = import.CreateExpressionController;
                    facts.SuppressAutoPlay = import.SuppressNonInteractiveAnimationAutoPlay;
                }
            return facts;
        }
    }
}
