using System.Collections.Generic;

namespace Samples.Shared
{
    /// <summary>
    /// The canonical, single-source-of-truth caveat registry for the demos. Replaces the scattered inline caveat
    /// strings (the old, gap-riddled `C#`/`N#` magic literals) with one densely-numbered list (C1..Cn, no gaps) that
    /// every demo renders from via <see cref="Render"/>. Keeping the text here (not duplicated per scene) means a
    /// caveat is worded once, numbered once, and documented once (see <c>docs/caveats.md</c>, generated from this list).
    ///
    /// Each demo declares only WHICH caveats apply (by the descriptive <see cref="Caveat"/> key); the id + text come
    /// from here. So a demo can never over-promise silently, and the README's "every scene carries a caveat banner"
    /// claim is backed by an actual shared component rather than hand-copied strings.
    /// </summary>
    public enum Caveat
    {
        /// <summary>Universal: the whole extension set is a draft.</summary>
        Draft,
        /// <summary>Animation import bakes CUBICSPLINE tangents to sampled LINEAR keys.</summary>
        CubicSplineToLinear,
        /// <summary>Expression names need not be unique, so the demos address expressions by array index.</summary>
        DuplicateExpressionLabels,
        /// <summary>Additive expression aggregation is normative; other property composition and writer mixing are host-defined.</summary>
        HostDefinedWriterMix,
        /// <summary>A camera hint's projection index does not round-trip through glTF.</summary>
        CameraProjectionOffWire,
        /// <summary>KHR_character marks the asset as containing at most one character and names no nodes.</summary>
        OneCharacterPerDocument,
        /// <summary>The optional Unity Humanoid adapter reports missing HumanTrait-required roles.</summary>
        SkeletonGracefulDegrade,
        /// <summary>The VRoid hero is VRM 1.0 (non-commercial); demos read only its KHR_character data.</summary>
        HeroNonCommercial,
        /// <summary>Geometric eye-aim is a demo convenience, not part of KHR_character.</summary>
        EyeAimNonSpec,
        /// <summary>Older external hero wire may lack required expression names.</summary>
        HeroPendingReexport,
    }

    public static class Caveats
    {
        // Declaration order == display order == dense C-numbering (C1, C2, ...). Add new caveats at the END so the
        // existing ids stay stable; never leave a gap. This ordering is the single source of truth for docs/caveats.md.
        private static readonly Caveat[] Order =
        {
            Caveat.Draft,
            Caveat.CubicSplineToLinear,
            Caveat.DuplicateExpressionLabels,
            Caveat.HostDefinedWriterMix,
            Caveat.CameraProjectionOffWire,
            Caveat.OneCharacterPerDocument,
            Caveat.SkeletonGracefulDegrade,
            Caveat.HeroNonCommercial,
            Caveat.EyeAimNonSpec,
            Caveat.HeroPendingReexport,
        };

        private static readonly Dictionary<Caveat, string> Bodies = new Dictionary<Caveat, string>
        {
            [Caveat.Draft] = "Tracks glTF PR #2512 (KHR_character / avatar) — a DRAFT extension set, not ratified; the wire may still change.",
            [Caveat.CubicSplineToLinear] = "Animation import bakes CUBICSPLINE tangents to sampled LINEAR keys (curve shape approximated).",
            [Caveat.DuplicateExpressionLabels] = "Duplicate expression names are valid, so a name does not identify an expression; the demos address expressions by their authoritative array index.",
            [Caveat.HostDefinedWriterMix] = "Additive expression components compose as y = b + sum(s - n), with no clamp. Composition of shared rotation, scale, Boolean and integer responses, and mixing with other animation writers, is host-defined.",
            [Caveat.CameraProjectionOffWire] = "A camera hint's projection index does not round-trip through glTF.",
            [Caveat.OneCharacterPerDocument] = "KHR_character marks the asset as containing at most one character; it names no root or member nodes.",
            [Caveat.SkeletonGracefulDegrade] = "The optional Unity Humanoid adapter reports Degraded when its selected mapping lacks a HumanTrait-required role; the glTF mapping itself is not thereby invalid.",
            [Caveat.HeroNonCommercial] = "The VRoid \"hero\" is VRM 1.0 (non-commercial); the demos read only its KHR_character data. The synthetic SC-* fallbacks are CC0.",
            [Caveat.EyeAimNonSpec] = "Geometric eye-aim is a demo convenience, not part of KHR_character.",
            [Caveat.HeroPendingReexport] = "An older external hero may lack required expression names. Its invalid expression data is rejected and expression demos use a synthetic fallback. The committed hero wire is normalized; shared eye rotation targets are valid.",
        };

        /// <summary>Stable display id for a caveat, e.g. <c>"C1"</c>. Dense (no gaps) by construction.</summary>
        public static string Id(Caveat c) => "C" + (System.Array.IndexOf(Order, c) + 1);

        /// <summary>The caveat's wording, without its id.</summary>
        public static string Body(Caveat c) => Bodies.TryGetValue(c, out var t) ? t : c.ToString();

        /// <summary>A single rendered line, e.g. <c>"[C1] Tracks glTF PR #2512 …"</c>.</summary>
        public static string Line(Caveat c) => $"[{Id(c)}] {Body(c)}";

        /// <summary>The full canonical list in id order — used by docs generation and the "all caveats" reference.</summary>
        public static IEnumerable<Caveat> All => Order;

        /// <summary>Render the given caveats as label rows on a demo panel (a "Caveats:" header + one line each). No-op
        /// when <paramref name="ui"/> is null or no caveats are passed, so callers can invoke it unconditionally.</summary>
        public static void Render(DemoUiBuilder ui, params Caveat[] caveats)
        {
            if (ui == null || caveats == null || caveats.Length == 0) return;
            ui.AddLabel("Caveats (demo limitations — see docs/caveats.md):");
            foreach (var c in caveats)
                ui.AddLabel(Line(c));
        }

        /// <summary>
        /// <paramref name="caveats"/>, plus <see cref="Caveat.HeroPendingReexport"/> while
        /// <see cref="CharacterLoader.HeroNeedsReexport"/>, for demos that load or offer the hero.
        /// </summary>
        public static Caveat[] WithHeroStatus(params Caveat[] caveats)
        {
            var list = new List<Caveat>(caveats ?? System.Array.Empty<Caveat>());
            if (CharacterLoader.HeroNeedsReexport && !list.Contains(Caveat.HeroPendingReexport))
                list.Add(Caveat.HeroPendingReexport);
            return list.ToArray();
        }

        /// <summary>
        /// <see cref="WithHeroStatus"/> for a demo that loads its default through
        /// <see cref="CharacterLoader.LoadDemoCharacterAsync"/> and reloads its scene to change character.
        /// <paramref name="resolvedPath"/> is the demo's path after <see cref="CharacterPicker.ResolvePath"/>; when it
        /// is empty and that default is the featured character, the hero is not on screen, so the hero caveats are dropped.
        /// </summary>
        public static Caveat[] WithHeroStatusFor(string resolvedPath, params Caveat[] caveats)
        {
            if (!string.IsNullOrEmpty(resolvedPath) || !CharacterLoader.WouldLoadFeatured)
                return WithHeroStatus(caveats);
            var list = new List<Caveat>(caveats ?? System.Array.Empty<Caveat>());
            list.Remove(Caveat.HeroNonCommercial);
            list.Remove(Caveat.HeroPendingReexport);
            return list.ToArray();
        }

        /// <summary>Convenience for callers that already have a single uGUI label to fill (e.g. one banner
        /// text element): returns the caveats joined one per line.</summary>
        public static string Join(params Caveat[] caveats)
        {
            if (caveats == null || caveats.Length == 0) return string.Empty;
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < caveats.Length; i++)
            {
                if (i > 0) sb.Append('\n');
                sb.Append(Line(caveats[i]));
            }
            return sb.ToString();
        }
    }
}
