using System.IO;
using UnityEngine;

namespace KhrCharacterDebug
{
    /// <summary>
    /// The glTF JSON a subject was imported from, which the debug views need for their FILE and SPEC-CALC layers.
    /// UnityGLTF keeps no copy of it, so whoever imports the file supplies it here, on the imported scene root: as
    /// JSON text, as the GLB/glTF bytes, or as a file path that is read on first use. A subject without one still
    /// gets the UNITY and POLICY layers, and its FILE column says the JSON was not supplied. Only the file name is
    /// ever shown; a path stays private.
    /// </summary>
    [DisallowMultipleComponent]
    public class KhrSourceJson : MonoBehaviour
    {
        [SerializeField] private string _fileName;
        [SerializeField, HideInInspector] private string _path;

        private string _json;
        private string _sha256;
        private FileFacts _facts;
        private bool _parsed;

        /// <summary>The source file name without its folder, or null for an import from memory.</summary>
        public string FileName => string.IsNullOrEmpty(_fileName) ? null : _fileName;

        /// <summary>True when the source was handed over as JSON or bytes rather than a file path.</summary>
        public bool FromMemory { get; private set; }

        /// <summary>
        /// A credit line for the footer when the file carries none in <c>asset.copyright</c>, for example the author
        /// and licence from the app's attribution list.
        /// </summary>
        public string Credit { get; set; }

        /// <summary>The footer credit: <see cref="Credit"/>, else the file's <c>asset.copyright</c>.</summary>
        public string EffectiveCredit
        {
            get
            {
                if (!string.IsNullOrEmpty(Credit)) return Credit;
                string copyright = Facts?.AssetCopyright;
                return string.IsNullOrEmpty(copyright) ? null : "Credit: " + copyright;
            }
        }

        /// <summary>Optional choices the importing host reports for the POLICY column.</summary>
        public PolicyFacts Policy { get; set; }

        public bool HasSource => _json != null || !string.IsNullOrEmpty(_path);

        /// <summary>Supplies the glTF JSON text. <paramref name="fileName"/> is shown without its folder.</summary>
        public void SetSourceJson(string json, string fileName = null)
        {
            ClearSource(fileName);
            _json = json;
            FromMemory = true;
        }

        /// <summary>Supplies the GLB or .gltf bytes; only the JSON chunk and a hash of the bytes are kept.</summary>
        public void SetSourceBytes(byte[] bytes, string fileName = null)
        {
            ClearSource(fileName);
            _json = FileFacts.ExtractJson(bytes);
            if (_json != null)
                using (var hash = System.Security.Cryptography.SHA256.Create())
                    _sha256 = string.Concat(System.Array.ConvertAll(hash.ComputeHash(bytes), b => b.ToString("x2")));
            FromMemory = true;
        }

        /// <summary>Supplies a file path; the file is read the first time <see cref="Facts"/> is asked for.</summary>
        public void SetSourcePath(string path)
        {
            ClearSource(Path.GetFileName(path));
            _path = path;
            FromMemory = false;
        }

        /// <summary>The parsed FILE layer, or null when no source was supplied or it is not glTF JSON.</summary>
        public FileFacts Facts
        {
            get
            {
                if (_parsed) return _facts;
                _parsed = true;
                if (_json != null)
                    _facts = FileFacts.Parse(_json, FileName, _sha256);
                else if (!string.IsNullOrEmpty(_path) && File.Exists(_path))
                    _facts = FileFacts.FromGlb(File.ReadAllBytes(_path), FileName);
                return _facts;
            }
        }

        /// <summary>The FILE layer of a subject, or null.</summary>
        public static FileFacts FactsFor(GameObject subject)
        {
            var source = subject != null ? subject.GetComponent<KhrSourceJson>() : null;
            return source != null ? source.Facts : null;
        }

        private void ClearSource(string fileName)
        {
            _fileName = string.IsNullOrEmpty(fileName) ? null : Path.GetFileName(fileName);
            _path = null;
            _json = null;
            _sha256 = null;
            _facts = null;
            _parsed = false;
        }
    }
}
