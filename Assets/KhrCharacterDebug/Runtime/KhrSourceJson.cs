using System;
using System.IO;
using UnityEngine;

namespace KhrCharacterDebug
{
    /// <summary>
    /// The glTF JSON a subject was imported from, which the debug views need for their FILE and SPEC-CALC layers.
    /// UnityGLTF keeps no copy of it, so whoever imports the file supplies it here, on the imported scene root: as
    /// JSON text, as the GLB/glTF bytes, or as a file path. Nothing is read, parsed or hashed until a view asks; a
    /// GLB file is read only up to its JSON chunk. A subject without one still gets the UNITY and POLICY layers, and
    /// its FILE column says the JSON was not supplied or why it did not parse. Only the file name is ever shown; a
    /// path stays private and is never serialized.
    /// </summary>
    [DisallowMultipleComponent]
    public class KhrSourceJson : MonoBehaviour
    {
        [SerializeField] private string _fileName;
        [NonSerialized] private string _path;

        private string _json;
        private byte[] _bytes;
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

        public bool HasSource => _json != null || _bytes != null || !string.IsNullOrEmpty(_path);

        /// <summary>Why the supplied source gave no FILE layer (read after <see cref="Facts"/>), or null.</summary>
        public string ParseError { get; private set; }

        /// <summary>Supplies the glTF JSON text. <paramref name="fileName"/> is shown without its folder.</summary>
        public void SetSourceJson(string json, string fileName = null)
        {
            ClearSource(fileName);
            _json = json;
            FromMemory = true;
        }

        /// <summary>
        /// Supplies the GLB or .gltf bytes. They are kept by reference (not copied); the JSON is extracted on first
        /// use and the bytes are hashed only if <see cref="FileFacts.Sha256"/> is read.
        /// </summary>
        public void SetSourceBytes(byte[] bytes, string fileName = null)
        {
            ClearSource(fileName);
            _bytes = bytes;
            FromMemory = true;
        }

        /// <summary>Supplies a file path; the file is read the first time <see cref="Facts"/> is asked for.</summary>
        public void SetSourcePath(string path)
        {
            ClearSource(Path.GetFileName(path));
            _path = path;
            FromMemory = false;
        }

        /// <summary>The parsed FILE layer, parsed once; null when no source was supplied or it did not parse.</summary>
        public FileFacts Facts
        {
            get
            {
                if (_parsed) return _facts;
                _parsed = true;
                string error = null;
                try
                {
                    if (_json != null) _facts = FileFacts.Parse(_json, FileName, null, out error);
                    else if (_bytes != null) _facts = FileFacts.FromGlb(_bytes, FileName, out error);
                    else if (!string.IsNullOrEmpty(_path)) _facts = FileFacts.FromFile(_path, out error);
                }
                catch (Exception e)
                {
                    _facts = null;
                    error = FileFacts.Describe(e);
                }
                ParseError = _facts == null ? error : null;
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
            _bytes = null;
            _facts = null;
            _parsed = false;
            ParseError = null;
        }
    }
}
