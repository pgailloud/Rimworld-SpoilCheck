using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace SpoilCheckTextGen;

/// <summary>
/// Shared, reusable, versioned Spoil Check Manifest Validator & Generator (v1.1.0).
/// Reads a single source-of-truth XML manifest (Spoilers/spoilcheck_secrets.xml, schemaVersion="1") and generates:
///   1. Playable RimWorld Keyed XML files in 1.7/Languages/<Lang>/Keyed/<KeyPrefix>_SpoilCheck_Generated.xml
///      (ONLY for languages explicitly declared in the manifest — never touches third-party language folders,
///       and strictly EXCLUDES documentary <Metadata> and technical <DevNotes>!)
///   2. Personal human-readable Markdown files with strict 3-tier confidentiality:
///      - Spoilers/01-DECOUVERTE.md  (non-revealing checkboxes preserving [x] state by stable ID + aggregated stats)
///      - Spoilers/02-INDICES.md     (collapsible <details> search guides only)
///      - Spoilers/03-REVELATIONS.md (collapsible <details> full reveals, full metadata, validation & developer notes)
///   3. Optional C# declarative registration class (SpoilCheckManifest.g.cs) so the distributed mod
///      functions completely without shipping the Spoilers/ folder or the source manifest.
/// </summary>
internal static class Program
{
    private const string GeneratorVersion = "1.1.0";
    private const int SupportedSchemaVersion = 1;
    private static readonly Regex ValidIdRegex = new(@"^[a-z0-9][a-z0-9._-]{1,127}$", RegexOptions.Compiled);
    private static readonly Regex ValidKeyPrefixRegex = new(@"^[A-Za-z][A-Za-z0-9_]{1,48}$", RegexOptions.Compiled);
    private static readonly Regex CheckboxLineRegex = new(@"^\s*-\s*\[(?<state>[xX ])\].*?(?:<!--\s*sc-id:(?<cid>[a-z0-9][a-z0-9._-]{1,127})\s*-->|`(?<bid>[a-z0-9][a-z0-9._-]{1,127})`)", RegexOptions.Compiled);
    private static readonly HashSet<string> ValidCategories = new(StringComparer.Ordinal) { "Discovery", "Exploit", "Interaction" };
    private static readonly HashSet<string> ValidOptionTypes = new(StringComparer.OrdinalIgnoreCase) { "bool", "int", "float", "string" };
    private static readonly HashSet<string> ValidFloatDisplayModes = new(StringComparer.OrdinalIgnoreCase) { "Raw", "PercentRatio", "PercentDirect", "Multiplier" };

    private static int Main(string[] args)
    {
        if (args.Length == 0 || args.Contains("--help") || args.Contains("-h"))
        {
            PrintUsage();
            return 0;
        }

        string manifestPath = null;
        string modRoot = null;
        string versionDir = "1.7";
        string csharpOut = null;
        string csharpNamespace = null;
        bool generateMarkdown = true;

        for (int i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--manifest":
                    manifestPath = NextArg(args, ref i);
                    break;
                case "--mod-root":
                    modRoot = NextArg(args, ref i);
                    break;
                case "--version-dir":
                    versionDir = NextArg(args, ref i);
                    break;
                case "--csharp-out":
                    csharpOut = NextArg(args, ref i);
                    break;
                case "--namespace":
                    csharpNamespace = NextArg(args, ref i);
                    break;
                case "--no-markdown":
                    generateMarkdown = false;
                    break;
            }
        }

        if (string.IsNullOrWhiteSpace(manifestPath))
        {
            Console.Error.WriteLine("error SCG000: --manifest <path> is required.");
            return 1;
        }

        manifestPath = Path.GetFullPath(manifestPath);
        if (!File.Exists(manifestPath))
        {
            Console.Error.WriteLine($"{manifestPath}(1,1): error SCG000: Manifest file not found.");
            return 1;
        }

        modRoot = string.IsNullOrWhiteSpace(modRoot)
            ? Path.GetFullPath(Path.Combine(Path.GetDirectoryName(manifestPath)!, ".."))
            : Path.GetFullPath(modRoot);

        var errors = new List<string>();
        XDocument doc;
        try
        {
            doc = XDocument.Load(manifestPath, LoadOptions.SetLineInfo);
        }
        catch (XmlException xex)
        {
            Console.Error.WriteLine($"{manifestPath}({xex.LineNumber},{xex.LinePosition}): error SCG000: XML syntax error: {xex.Message}");
            return 1;
        }

        var root = doc.Root;
        if (root == null || root.Name.LocalName != "SpoilCheckManifest")
        {
            ReportError(errors, manifestPath, root, "SCG001", "Root element must be <SpoilCheckManifest schemaVersion=\"1\">.");
            return FlushErrors(errors);
        }

        string schemaStr = (string)root.Attribute("schemaVersion");
        if (!int.TryParse(schemaStr, out int schemaVer) || schemaVer != SupportedSchemaVersion)
        {
            ReportError(errors, manifestPath, root, "SCG001", $"Unsupported or missing schemaVersion '{schemaStr}'. Expected '{SupportedSchemaVersion}'.");
        }

        string modPackageId = ((string)root.Element("ModPackageId") ?? "").Trim();
        string modName = ((string)root.Element("ModName") ?? "").Trim();
        string keyPrefix = ((string)root.Element("KeyPrefix") ?? "").Trim();
        string markdownLang = ((string)root.Element("MarkdownLanguage") ?? "French").Trim();

        if (string.IsNullOrEmpty(modPackageId))
            ReportError(errors, manifestPath, root, "SCG002", "<ModPackageId> is required.");
        if (string.IsNullOrEmpty(modName))
            modName = modPackageId;
        if (string.IsNullOrEmpty(keyPrefix) || !ValidKeyPrefixRegex.IsMatch(keyPrefix))
            ReportError(errors, manifestPath, root, "SCG002", $"<KeyPrefix> '{keyPrefix}' must start with a letter and contain only [A-Za-z0-9_].");

        var declaredLanguages = root.Element("Languages")?
            .Elements("li")
            .Select(e => e.Value.Trim())
            .Where(v => !string.IsNullOrEmpty(v))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList() ?? new List<string>();

        if (declaredLanguages.Count == 0)
            ReportError(errors, manifestPath, root, "SCG002", "<Languages> must declare at least one language (e.g. <li>English</li>).");

        if (!declaredLanguages.Contains(markdownLang, StringComparer.OrdinalIgnoreCase) && declaredLanguages.Count > 0)
            markdownLang = declaredLanguages[0];

        var secrets = new List<ParsedSecret>();
        var secretIds = new HashSet<string>(StringComparer.Ordinal);
        var secretsElem = root.Element("Secrets");
        if (secretsElem != null)
        {
            foreach (var se in secretsElem.Elements("Secret"))
            {
                var ps = ParseAndValidateSecret(manifestPath, se, modPackageId, keyPrefix, declaredLanguages, secretIds, errors);
                if (ps != null)
                    secrets.Add(ps);
            }
        }

        var options = new List<ParsedOption>();
        var optionIds = new HashSet<string>(StringComparer.Ordinal);
        var optionsElem = root.Element("Options");
        if (optionsElem != null)
        {
            foreach (var oe in optionsElem.Elements("Option"))
            {
                var po = ParseAndValidateOption(manifestPath, oe, modPackageId, keyPrefix, declaredLanguages, optionIds, errors);
                if (po != null)
                    options.Add(po);
            }
        }

        if (errors.Count > 0)
            return FlushErrors(errors);

        // 1. Generate Keyed XML strictly for declared languages (NEVER includes <Metadata> or <DevNotes>)
        foreach (var lang in declaredLanguages)
        {
            string keyedDir = Path.Combine(modRoot, versionDir, "Languages", lang, "Keyed");
            Directory.CreateDirectory(keyedDir);
            string keyedPath = Path.Combine(keyedDir, $"{keyPrefix}_SpoilCheck_Generated.xml");
            WriteKeyedXml(keyedPath, lang, secrets, options);
        }

        // 2. Generate personal 01/02/03 Markdown files in Spoilers/
        if (generateMarkdown)
        {
            string spoilersDir = Path.GetDirectoryName(manifestPath)!;
            Directory.CreateDirectory(spoilersDir);
            WriteMarkdown01(Path.Combine(spoilersDir, "01-DECOUVERTE.md"), modName, markdownLang, secrets, options);
            WriteMarkdown02(Path.Combine(spoilersDir, "02-INDICES.md"), modName, markdownLang, secrets);
            WriteMarkdown03(Path.Combine(spoilersDir, "03-REVELATIONS.md"), modName, markdownLang, secrets, options);
        }

        // 3. Optional generated C# registration class (NEVER includes <Metadata> or <DevNotes>)
        if (!string.IsNullOrWhiteSpace(csharpOut))
        {
            string csPath = Path.GetFullPath(csharpOut);
            Directory.CreateDirectory(Path.GetDirectoryName(csPath)!);
            string ns = string.IsNullOrWhiteSpace(csharpNamespace) ? keyPrefix : csharpNamespace.Trim();
            WriteCSharpRegistration(csPath, ns, modPackageId, modName, secrets, options);
        }

        Console.WriteLine($"[SpoilCheckTextGen v{GeneratorVersion}] Generated {secrets.Count} secret(s), {options.Count} option(s), {declaredLanguages.Count} language(s) for '{modPackageId}'.");
        return 0;
    }

    private static ParsedSecret ParseAndValidateSecret(
        string file,
        XElement se,
        string modPackageId,
        string keyPrefix,
        List<string> languages,
        HashSet<string> seenIds,
        List<string> errors)
    {
        string id = ((string)se.Attribute("id") ?? (string)se.Element("Id") ?? "").Trim();
        if (string.IsNullOrEmpty(id) || !ValidIdRegex.IsMatch(id))
            ReportError(errors, file, se, "SCG003", $"Invalid secret id '{id}'. Must be strictly lowercase and match ^[a-z0-9][a-z0-9._-]{{1,127}}$ (use <Metadata><LegacyId> if migrating an older ID).");
        else if (!seenIds.Add(id))
            ReportError(errors, file, se, "SCG003", $"Duplicate secret id '{id}' in manifest.");

        string category = ((string)se.Attribute("category") ?? (string)se.Element("Category") ?? "Discovery").Trim();
        if (!ValidCategories.Contains(category))
            ReportError(errors, file, se, "SCG004", $"Secret '{id}' has unknown category '{category}'. Allowed: Discovery, Exploit, Interaction.");

        var relatedMods = ReadStringList(se.Element("RelatedMods"));
        var requiredMods = ReadStringList(se.Element("RequiredMods"));
        var anyRequiredMods = ReadStringList(se.Element("AnyRequiredMods"));
        var linkedOptions = ReadStringList(se.Element("LinkedOptions"));

        if (category == "Interaction" && relatedMods.Count < 2)
            ReportError(errors, file, se, "SCG006", $"Interaction secret '{id}' must list at least 2 <RelatedMods> entries.");

        string slug = MakeSafeKeySlug(id);
        string titleKey = $"{keyPrefix}_SC_{slug}_Title";
        string hintKey = $"{keyPrefix}_SC_{slug}_Hint";
        string revealKey = $"{keyPrefix}_SC_{slug}_Reveal";

        var textsByLang = new Dictionary<string, (string Title, string Hint, string Reveal)>(StringComparer.OrdinalIgnoreCase);
        var textsElem = se.Element("Texts");
        foreach (var lang in languages)
        {
            var le = textsElem?.Elements().FirstOrDefault(e => string.Equals(e.Name.LocalName, lang, StringComparison.OrdinalIgnoreCase));
            if (le == null)
            {
                ReportError(errors, file, se, "SCG005", $"Secret '{id}' is missing <Texts><{lang}> block.");
                continue;
            }
            string t = ((string)le.Element("Title") ?? "").Trim();
            string h = ((string)le.Element("Hint") ?? "").Trim();
            string r = ((string)le.Element("Reveal") ?? "").Trim();
            if (string.IsNullOrEmpty(t)) ReportError(errors, file, le, "SCG005", $"Secret '{id}' missing <Title> for language '{lang}'.");
            if (string.IsNullOrEmpty(h)) ReportError(errors, file, le, "SCG005", $"Secret '{id}' missing <Hint> for language '{lang}'.");
            if (string.IsNullOrEmpty(r)) ReportError(errors, file, le, "SCG005", $"Secret '{id}' missing <Reveal> for language '{lang}'.");
            textsByLang[lang] = (t, h, r);
        }

        string prereqFlags = ((string)se.Element("PrerequisiteFlags") ?? "").Trim();
        string obsFlags = ((string)se.Element("ObservationFlags") ?? "UnfoggedZone,DirectObservation").Trim();
        string combineMode = ((string)se.Element("CombineMode") ?? "AllOf").Trim();
        string obsLevel = ((string)se.Element("ObservationLevel") ?? "Normal").Trim();
        float attentiveSec = float.TryParse((string)se.Element("AttentiveDurationSeconds") ?? "1.5", NumberStyles.Float, CultureInfo.InvariantCulture, out var f) ? f : 1.5f;
        bool attentiveCumulative = bool.TryParse((string)se.Element("AttentiveCumulative") ?? "false", out var ac) && ac;
        bool obsAfter = bool.TryParse((string)se.Element("ObservableAfterAction") ?? "false", out var oa) && oa;
        bool allowMissed = !bool.TryParse((string)se.Element("AllowMissedOpportunityLetter") ?? "true", out var am) || am;

        // Optional documentary metadata & developer-only technical notes (NEVER shipped in game files)
        var metaElem = se.Element("Metadata");
        var metadata = new SecretMetadata(
            Rarity: ReadOptionalChild(metaElem, se, "Rarity"),
            Dlc: ReadOptionalChild(metaElem, se, "Dlc"),
            LegacyId: ReadOptionalChild(metaElem, se, "LegacyId"),
            IntroducedIn: ReadOptionalChild(metaElem, se, "IntroducedIn"),
            ValidationNotes: ReadOptionalChild(metaElem, se, "ValidationNotes"));
        string devNotes = ((string)se.Element("DevNotes") ?? "").Trim();

        return new ParsedSecret(
            id, category, modPackageId, relatedMods, requiredMods, anyRequiredMods, linkedOptions,
            titleKey, hintKey, revealKey, textsByLang,
            prereqFlags, obsFlags, combineMode, obsLevel, attentiveSec, attentiveCumulative, obsAfter, allowMissed,
            metadata, devNotes);
    }

    private static ParsedOption ParseAndValidateOption(
        string file,
        XElement oe,
        string modPackageId,
        string keyPrefix,
        List<string> languages,
        HashSet<string> seenIds,
        List<string> errors)
    {
        string id = ((string)oe.Attribute("id") ?? (string)oe.Element("Id") ?? "").Trim();
        if (string.IsNullOrEmpty(id) || !ValidIdRegex.IsMatch(id))
            ReportError(errors, file, oe, "SCG007", $"Invalid option id '{id}'. Must be strictly lowercase and match ^[a-z0-9][a-z0-9._-]{{1,127}}$.");
        else if (!seenIds.Add(id))
            ReportError(errors, file, oe, "SCG007", $"Duplicate option id '{id}' in manifest.");

        string typeStr = ((string)oe.Attribute("type") ?? (string)oe.Element("Type") ?? "bool").Trim().ToLowerInvariant();
        if (!ValidOptionTypes.Contains(typeStr))
            ReportError(errors, file, oe, "SCG007", $"Option '{id}' has invalid type '{typeStr}'. Allowed: bool, int, float, string.");

        string defaultVal = ((string)oe.Attribute("default") ?? (string)oe.Element("Default") ?? "").Trim();
        var reqSecrets = ReadStringList(oe.Element("RequiredSecrets"));
        if (reqSecrets.Count == 0)
            ReportError(errors, file, oe, "SCG007", $"Secret option '{id}' must reference at least one secret in <RequiredSecrets>.");

        // Optional v1.1 numeric bounds, step & float displayMode
        string minStr = ((string)oe.Attribute("min") ?? (string)oe.Element("Min") ?? "").Trim();
        string maxStr = ((string)oe.Attribute("max") ?? (string)oe.Element("Max") ?? "").Trim();
        string stepStr = ((string)oe.Attribute("step") ?? (string)oe.Element("Step") ?? "").Trim();
        string displayModeStr = ((string)oe.Attribute("displayMode") ?? (string)oe.Element("DisplayMode") ?? "Raw").Trim();

        bool hasRange = false;
        float minVal = 0f, maxVal = 0f, stepVal = 0f;
        if (!string.IsNullOrEmpty(minStr) || !string.IsNullOrEmpty(maxStr))
        {
            if (!float.TryParse(minStr, NumberStyles.Float, CultureInfo.InvariantCulture, out minVal) ||
                !float.TryParse(maxStr, NumberStyles.Float, CultureInfo.InvariantCulture, out maxVal))
            {
                ReportError(errors, file, oe, "SCG007", $"Option '{id}' must specify valid numeric 'min' and 'max' values when declaring a range.");
            }
            else
            {
                hasRange = true;
            }
        }
        if (!string.IsNullOrEmpty(stepStr))
        {
            if (!float.TryParse(stepStr, NumberStyles.Float, CultureInfo.InvariantCulture, out stepVal) || stepVal < 0f)
                ReportError(errors, file, oe, "SCG007", $"Option '{id}' has invalid step '{stepStr}'.");
        }
        if (!ValidFloatDisplayModes.Contains(displayModeStr))
        {
            ReportError(errors, file, oe, "SCG007", $"Option '{id}' has invalid displayMode '{displayModeStr}'. Allowed: Raw, PercentRatio, PercentDirect, Multiplier.");
            displayModeStr = "Raw";
        }
        else
        {
            displayModeStr = ValidFloatDisplayModes.First(m => string.Equals(m, displayModeStr, StringComparison.OrdinalIgnoreCase));
        }

        string slug = MakeSafeKeySlug(id);
        string labelKey = $"{keyPrefix}_SCOpt_{slug}_Label";
        string tipKey = $"{keyPrefix}_SCOpt_{slug}_Tip";

        var textsByLang = new Dictionary<string, (string Label, string Tooltip)>(StringComparer.OrdinalIgnoreCase);
        var textsElem = oe.Element("Texts");
        foreach (var lang in languages)
        {
            var le = textsElem?.Elements().FirstOrDefault(e => string.Equals(e.Name.LocalName, lang, StringComparison.OrdinalIgnoreCase));
            if (le == null)
            {
                ReportError(errors, file, oe, "SCG005", $"Option '{id}' is missing <Texts><{lang}> block.");
                continue;
            }
            string lbl = ((string)le.Element("Label") ?? "").Trim();
            string tip = ((string)le.Element("Tooltip") ?? "").Trim();
            if (string.IsNullOrEmpty(lbl)) ReportError(errors, file, le, "SCG005", $"Option '{id}' missing <Label> for language '{lang}'.");
            textsByLang[lang] = (lbl, tip);
        }

        string devNotes = ((string)oe.Element("DevNotes") ?? "").Trim();

        return new ParsedOption(
            id, modPackageId, typeStr, defaultVal, reqSecrets, labelKey, tipKey, textsByLang,
            hasRange, minVal, maxVal, stepVal, displayModeStr, devNotes);
    }

    private static string ReadOptionalChild(XElement metaElem, XElement secretElem, string name)
    {
        return ((string)metaElem?.Element(name) ?? (string)secretElem?.Element(name) ?? "").Trim();
    }

    private static void WriteKeyedXml(string path, string lang, List<ParsedSecret> secrets, List<ParsedOption> options)
    {
        var root = new XElement("LanguageData");
        root.Add(new XComment($" Auto-generated by SpoilCheckTextGen v{GeneratorVersion} — DO NOT EDIT MANUALLY. Add third-party translations in separate language folders or separate Keyed XML files. "));

        foreach (var s in secrets)
        {
            if (!s.Texts.TryGetValue(lang, out var t)) continue;
            root.Add(new XElement(s.TitleKey, t.Title));
            root.Add(new XElement(s.HintKey, t.Hint));
            root.Add(new XElement(s.RevealKey, t.Reveal));
        }

        foreach (var o in options)
        {
            if (!o.Texts.TryGetValue(lang, out var t)) continue;
            root.Add(new XElement(o.LabelKey, t.Label));
            if (!string.IsNullOrEmpty(t.Tooltip))
                root.Add(new XElement(o.TipKey, t.Tooltip));
        }

        var xdoc = new XDocument(new XDeclaration("1.0", "utf-8", null), root);
        WriteIfChanged(path, xdoc.ToString() + Environment.NewLine);
    }

    private static HashSet<string> ReadCheckedIdsFromMarkdown01(string path)
    {
        var checkedIds = new HashSet<string>(StringComparer.Ordinal);
        if (!File.Exists(path))
            return checkedIds;

        foreach (string line in File.ReadAllLines(path, Encoding.UTF8))
        {
            var m = CheckboxLineRegex.Match(line);
            if (!m.Success)
                continue;
            string st = m.Groups["state"].Value;
            if (!string.Equals(st, "x", StringComparison.OrdinalIgnoreCase))
                continue;
            string id = m.Groups["cid"].Success ? m.Groups["cid"].Value : m.Groups["bid"].Value;
            if (!string.IsNullOrEmpty(id))
                checkedIds.Add(id);
        }
        return checkedIds;
    }

    private static void WriteMarkdown01(string path, string modName, string lang, List<ParsedSecret> secrets, List<ParsedOption> options)
    {
        // Preserve player/reviewer checkbox states by stable secret ID across regenerations
        var checkedIds = ReadCheckedIdsFromMarkdown01(path);
        int checkedCount = secrets.Count(s => checkedIds.Contains(s.Id));

        var sb = new StringBuilder();
        sb.AppendLine($"# 01 — Découverte ({modName})");
        sb.AppendLine();
        sb.AppendLine("> Fichier personnel généré automatiquement depuis `spoilcheck_secrets.xml` (non requis en jeu).");
        sb.AppendLine("> Les cases cochées `[x]` sont préservées automatiquement par identifiant stable lors des régénérations.");
        sb.AppendLine();

        // Aggregated non-revealing statistics
        AppendAggregatedStats(sb, secrets, options, checkedCount, includeCheckedCount: true);

        foreach (var s in secrets)
        {
            var t = s.Texts[lang];
            string box = checkedIds.Contains(s.Id) ? "x" : " ";

            // Strictly non-revealing badges ONLY (NEVER Hints, Reveals, ValidationNotes, DevNotes, or LegacyId)
            var badges = new List<string> { $"*{s.Category}*" };
            if (!string.IsNullOrEmpty(s.Metadata.Rarity))
                badges.Add($"Rareté : {s.Metadata.Rarity}");
            if (!string.IsNullOrEmpty(s.Metadata.Dlc))
                badges.Add($"DLC : {s.Metadata.Dlc}");
            if (!string.IsNullOrEmpty(s.Metadata.IntroducedIn))
                badges.Add($"v{s.Metadata.IntroducedIn}");

            sb.AppendLine($"- [{box}] **{t.Title}** (`{s.Id}` — {string.Join(" · ", badges)}) <!-- sc-id:{s.Id} -->");
        }
        WriteIfChanged(path, sb.ToString());
    }

    private static void WriteMarkdown02(string path, string modName, string lang, List<ParsedSecret> secrets)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"# 02 — Indices & Guides de recherche ({modName})");
        sb.AppendLine();
        sb.AppendLine("> Fichier personnel généré automatiquement depuis `spoilcheck_secrets.xml` (non requis en jeu).");
        sb.AppendLine("> Dépliez uniquement l'entrée souhaitée pour consulter son guide de recherche.");
        sb.AppendLine();
        foreach (var s in secrets)
        {
            var t = s.Texts[lang];
            sb.AppendLine("<details>");
            sb.AppendLine($"<summary><strong>{EscapeHtml(t.Title)}</strong> (<code>{EscapeHtml(s.Id)}</code>)</summary>");
            sb.AppendLine();
            sb.AppendLine(t.Hint);
            sb.AppendLine();
            sb.AppendLine("</details>");
            sb.AppendLine();
        }
        WriteIfChanged(path, sb.ToString());
    }

    private static void WriteMarkdown03(string path, string modName, string lang, List<ParsedSecret> secrets, List<ParsedOption> options)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"# 03 — Révélations complètes ({modName})");
        sb.AppendLine();
        sb.AppendLine("> Fichier personnel généré automatiquement depuis `spoilcheck_secrets.xml` (non requis en jeu).");
        sb.AppendLine("> Contient les explications complètes, les métadonnées complètes et les notes techniques développeurs (exclues des fichiers distribués en jeu).");
        sb.AppendLine();

        AppendAggregatedStats(sb, secrets, options, checkedCount: 0, includeCheckedCount: false);

        foreach (var s in secrets)
        {
            var t = s.Texts[lang];
            sb.AppendLine("<details>");
            sb.AppendLine($"<summary><strong>{EscapeHtml(t.Title)}</strong> (<code>{EscapeHtml(s.Id)}</code> — <em>{EscapeHtml(s.Category)}</em>)</summary>");
            sb.AppendLine();
            sb.AppendLine(t.Reveal);

            var metaItems = new List<string>();
            if (!string.IsNullOrEmpty(s.Metadata.Rarity)) metaItems.Add($"Rareté : `{s.Metadata.Rarity}`");
            if (!string.IsNullOrEmpty(s.Metadata.Dlc)) metaItems.Add($"DLC : `{s.Metadata.Dlc}`");
            if (!string.IsNullOrEmpty(s.Metadata.IntroducedIn)) metaItems.Add($"Introduit en : `{s.Metadata.IntroducedIn}`");
            if (!string.IsNullOrEmpty(s.Metadata.LegacyId)) metaItems.Add($"Ancien ID : `{s.Metadata.LegacyId}`");
            if (s.RequiredMods.Count > 0) metaItems.Add($"Mods requis (ET) : `{string.Join("`, `", s.RequiredMods)}`");
            if (s.AnyRequiredMods.Count > 0) metaItems.Add($"Mods requis (OU) : `{string.Join("`, `", s.AnyRequiredMods)}`");
            if (!string.IsNullOrEmpty(s.PrerequisiteFlags)) metaItems.Add($"Prérequis obligatoires : `{s.PrerequisiteFlags}`");
            if (s.LinkedOptions.Count > 0) metaItems.Add($"Options liées : `{string.Join("`, `", s.LinkedOptions)}`");

            if (metaItems.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("- " + string.Join("\n- ", metaItems));
            }

            if (!string.IsNullOrEmpty(s.Metadata.ValidationNotes))
            {
                sb.AppendLine();
                sb.AppendLine($"> **Notes de validation :** {s.Metadata.ValidationNotes}");
            }

            if (!string.IsNullOrEmpty(s.DevNotes))
            {
                sb.AppendLine();
                sb.AppendLine($"> **Notes techniques (développeurs uniquement) :** {s.DevNotes}");
            }

            sb.AppendLine();
            sb.AppendLine("</details>");
            sb.AppendLine();
        }

        if (options.Count > 0)
        {
            sb.AppendLine("## Options secrètes");
            sb.AppendLine();
            foreach (var o in options)
            {
                var t = o.Texts[lang];
                var extra = new List<string>
                {
                    $"type `{o.Type}`",
                    $"défaut `{o.DefaultValue}`"
                };
                if (o.HasRange)
                    extra.Add($"plage `{o.MinValue.ToString("0.###", CultureInfo.InvariantCulture)}..{o.MaxValue.ToString("0.###", CultureInfo.InvariantCulture)}`");
                if (o.Step > 0f)
                    extra.Add($"pas `{o.Step.ToString("0.###", CultureInfo.InvariantCulture)}`");
                if (!string.Equals(o.DisplayMode, "Raw", StringComparison.OrdinalIgnoreCase))
                    extra.Add($"affichage `{o.DisplayMode}`");
                extra.Add($"secrets requis : `{string.Join("`, `", o.RequiredSecrets)}`");

                sb.AppendLine($"- **{t.Label}** (`{o.Id}` — {string.Join(", ", extra)})");
                if (!string.IsNullOrEmpty(o.DevNotes))
                    sb.AppendLine($"  - *Notes techniques (développeurs) :* {o.DevNotes}");
            }
        }
        WriteIfChanged(path, sb.ToString());
    }

    private static void AppendAggregatedStats(StringBuilder sb, List<ParsedSecret> secrets, List<ParsedOption> options, int checkedCount, bool includeCheckedCount)
    {
        int discoveries = secrets.Count(s => s.Category == "Discovery");
        int exploits = secrets.Count(s => s.Category == "Exploit");
        int interactions = secrets.Count(s => s.Category == "Interaction");

        sb.AppendLine("## Statistiques");
        sb.AppendLine();
        if (includeCheckedCount)
            sb.AppendLine($"- **Progression cochée :** `{checkedCount} / {secrets.Count}`");
        sb.AppendLine($"- **Total secrets :** `{secrets.Count}` (`Discovery` : {discoveries} · `Exploit` : {exploits} · `Interaction` : {interactions})");
        if (options.Count > 0)
            sb.AppendLine($"- **Options secrètes liées :** `{options.Count}`");

        var byRarity = secrets.Where(s => !string.IsNullOrEmpty(s.Metadata.Rarity))
            .GroupBy(s => s.Metadata.Rarity, StringComparer.OrdinalIgnoreCase)
            .Select(g => $"{g.Key} ({g.Count()})")
            .ToList();
        if (byRarity.Count > 0)
            sb.AppendLine($"- **Par rareté :** {string.Join(" · ", byRarity)}");

        var byDlc = secrets.Where(s => !string.IsNullOrEmpty(s.Metadata.Dlc))
            .GroupBy(s => s.Metadata.Dlc, StringComparer.OrdinalIgnoreCase)
            .Select(g => $"{g.Key} ({g.Count()})")
            .ToList();
        if (byDlc.Count > 0)
            sb.AppendLine($"- **Par DLC :** {string.Join(" · ", byDlc)}");

        sb.AppendLine();
    }

    private static void WriteCSharpRegistration(string path, string ns, string modPackageId, string modName, List<ParsedSecret> secrets, List<ParsedOption> options)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"// Auto-generated by SpoilCheckTextGen v{GeneratorVersion} from spoilcheck_secrets.xml");
        sb.AppendLine("// Shipped compiled inside the mod assembly so the distributed mod needs NO Spoilers/ folder.");
        sb.AppendLine("// Documentary <Metadata> and technical <DevNotes> are intentionally excluded from runtime code.");
        sb.AppendLine("using SpoilCheck.Bridge;");
        sb.AppendLine();
        sb.AppendLine($"namespace {ns}");
        sb.AppendLine("{");
        sb.AppendLine("    public static class SpoilCheckManifestGenerated");
        sb.AppendLine("    {");
        sb.AppendLine("        public static void RegisterAll()");
        sb.AppendLine("        {");

        foreach (var s in secrets)
        {
            string flagsExpr = FormatFlagsExpr(s.ObservationFlags);
            string combineExpr = s.CombineMode.Equals("AnyOf", StringComparison.OrdinalIgnoreCase)
                ? "BridgeConditionCombineMode.AnyOf"
                : "BridgeConditionCombineMode.AllOf";
            string firstLang = s.Texts.Keys.First();
            var fb = s.Texts[firstLang];

            sb.AppendLine("            SpoilCheckBridge.RegisterSecret(new BridgeSecretRegistration");
            sb.AppendLine("            {");
            sb.AppendLine($"                Id = {Lit(s.Id)},");
            sb.AppendLine($"                Category = BridgeSecretCategory.{s.Category},");
            sb.AppendLine($"                OwnerModPackageId = {Lit(modPackageId)},");
            sb.AppendLine($"                OwnerModName = {Lit(modName)},");
            if (s.RelatedMods.Count > 0)
                sb.AppendLine($"                RelatedModPackageIds = new[] {{ {string.Join(", ", s.RelatedMods.Select(Lit))} }},");
            if (s.RequiredMods.Count > 0)
                sb.AppendLine($"                RequiredModPackageIds = new[] {{ {string.Join(", ", s.RequiredMods.Select(Lit))} }},");
            if (s.AnyRequiredMods.Count > 0)
                sb.AppendLine($"                AnyRequiredModPackageIds = new[] {{ {string.Join(", ", s.AnyRequiredMods.Select(Lit))} }},");
            sb.AppendLine($"                TitleKey = {Lit(s.TitleKey)},");
            sb.AppendLine($"                HintKey = {Lit(s.HintKey)},");
            sb.AppendLine($"                RevealKey = {Lit(s.RevealKey)},");
            sb.AppendLine($"                FallbackTitle = {Lit(fb.Title)},");
            sb.AppendLine($"                FallbackHint = {Lit(fb.Hint)},");
            sb.AppendLine($"                FallbackReveal = {Lit(fb.Reveal)},");
            if (!string.IsNullOrEmpty(s.PrerequisiteFlags))
                sb.AppendLine($"                PrerequisiteFlags = {FormatFlagsExpr(s.PrerequisiteFlags)},");
            sb.AppendLine($"                ObservationFlags = {flagsExpr},");
            sb.AppendLine($"                CombineMode = {combineExpr},");
            sb.AppendLine($"                ObservationLevel = BridgeObservationLevel.{s.ObservationLevel},");
            sb.AppendLine($"                AttentiveDurationSeconds = {s.AttentiveDurationSeconds.ToString("0.###", CultureInfo.InvariantCulture)}f,");
            if (s.AttentiveCumulative)
                sb.AppendLine("                AttentiveCumulative = true,");
            sb.AppendLine($"                ObservableAfterAction = {(s.ObservableAfterAction ? "true" : "false")},");
            sb.AppendLine($"                AllowMissedOpportunityLetter = {(s.AllowMissedOpportunityLetter ? "true" : "false")},");
            if (s.LinkedOptions.Count > 0)
                sb.AppendLine($"                LinkedOptionIds = new[] {{ {string.Join(", ", s.LinkedOptions.Select(Lit))} }},");
            sb.AppendLine("            });");
        }

        foreach (var o in options)
        {
            int typeCode = o.Type switch
            {
                "bool" => 0,
                "int" => 1,
                "float" => 2,
                _ => 3
            };
            string firstLang = o.Texts.Keys.First();
            var fb = o.Texts[firstLang];

            sb.AppendLine("            SpoilCheckBridge.RegisterOption(new BridgeOptionRegistration");
            sb.AppendLine("            {");
            sb.AppendLine($"                OptionId = {Lit(o.Id)},");
            sb.AppendLine($"                ModPackageId = {Lit(modPackageId)},");
            sb.AppendLine($"                LabelKey = {Lit(o.LabelKey)},");
            sb.AppendLine($"                TooltipKey = {Lit(o.TipKey)},");
            sb.AppendLine($"                FallbackLabel = {Lit(fb.Label)},");
            sb.AppendLine($"                FallbackTooltip = {Lit(fb.Tooltip)},");
            sb.AppendLine($"                ValueTypeCode = {typeCode},");
            sb.AppendLine($"                SerializedDefault = {Lit(o.DefaultValue)},");
            sb.AppendLine($"                RequiredSecretIds = new[] {{ {string.Join(", ", o.RequiredSecrets.Select(Lit))} }},");
            if (o.HasRange)
            {
                sb.AppendLine("                HasRange = true,");
                sb.AppendLine($"                MinValue = {o.MinValue.ToString("0.###", CultureInfo.InvariantCulture)}f,");
                sb.AppendLine($"                MaxValue = {o.MaxValue.ToString("0.###", CultureInfo.InvariantCulture)}f,");
            }
            if (o.Step > 0f)
                sb.AppendLine($"                Step = {o.Step.ToString("0.###", CultureInfo.InvariantCulture)}f,");
            if (!string.Equals(o.DisplayMode, "Raw", StringComparison.OrdinalIgnoreCase))
                sb.AppendLine($"                DisplayMode = BridgeFloatDisplayMode.{o.DisplayMode},");
            sb.AppendLine("            });");
        }

        sb.AppendLine("        }");
        sb.AppendLine("    }");
        sb.AppendLine("}");
        WriteIfChanged(path, sb.ToString());
    }

    private static string FormatFlagsExpr(string csv)
    {
        var parts = csv.Split(new[] { ',', '|', ' ' }, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0)
            return "BridgeObservationFlags.UnfoggedZone | BridgeObservationFlags.DirectObservation";
        return string.Join(" | ", parts.Select(p => $"BridgeObservationFlags.{p.Trim()}"));
    }

    private static string EscapeHtml(string s)
    {
        if (string.IsNullOrEmpty(s)) return string.Empty;
        return s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");
    }

    private static string Lit(string s)
    {
        if (s == null) return "null";
        return "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", "").Replace("\n", "\\n") + "\"";
    }

    private static List<string> ReadStringList(XElement parent)
    {
        if (parent == null) return new List<string>();
        return parent.Elements("li").Select(e => e.Value.Trim()).Where(v => !string.IsNullOrEmpty(v)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static string MakeSafeKeySlug(string id)
    {
        var sb = new StringBuilder(id.Length);
        foreach (char c in id)
            sb.Append(char.IsLetterOrDigit(c) ? c : '_');
        return sb.ToString();
    }

    private static void WriteIfChanged(string path, string content)
    {
        if (File.Exists(path) && File.ReadAllText(path, Encoding.UTF8) == content)
            return;
        File.WriteAllText(path, content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
    }

    private static void ReportError(List<string> errors, string file, XObject node, string code, string msg)
    {
        var info = node as IXmlLineInfo;
        int line = info != null && info.HasLineInfo() ? info.LineNumber : 1;
        int col = info != null && info.HasLineInfo() ? info.LinePosition : 1;
        errors.Add($"{file}({line},{col}): error {code}: {msg}");
    }

    private static int FlushErrors(List<string> errors)
    {
        foreach (var e in errors)
            Console.Error.WriteLine(e);
        return 1;
    }

    private static string NextArg(string[] args, ref int i)
    {
        if (i + 1 >= args.Length) return null;
        return args[++i];
    }

    private static void PrintUsage()
    {
        Console.WriteLine($"SpoilCheckTextGen v{GeneratorVersion}");
        Console.WriteLine("Usage: SpoilCheckTextGen --manifest <Spoilers/spoilcheck_secrets.xml> [--mod-root <dir>] [--version-dir 1.7] [--csharp-out <file.g.cs>] [--namespace <ns>] [--no-markdown]");
    }

    private sealed record SecretMetadata(
        string Rarity,
        string Dlc,
        string LegacyId,
        string IntroducedIn,
        string ValidationNotes);

    private sealed record ParsedSecret(
        string Id,
        string Category,
        string OwnerModPackageId,
        List<string> RelatedMods,
        List<string> RequiredMods,
        List<string> AnyRequiredMods,
        List<string> LinkedOptions,
        string TitleKey,
        string HintKey,
        string RevealKey,
        Dictionary<string, (string Title, string Hint, string Reveal)> Texts,
        string PrerequisiteFlags,
        string ObservationFlags,
        string CombineMode,
        string ObservationLevel,
        float AttentiveDurationSeconds,
        bool AttentiveCumulative,
        bool ObservableAfterAction,
        bool AllowMissedOpportunityLetter,
        SecretMetadata Metadata,
        string DevNotes);

    private sealed record ParsedOption(
        string Id,
        string ModPackageId,
        string Type,
        string DefaultValue,
        List<string> RequiredSecrets,
        string LabelKey,
        string TipKey,
        Dictionary<string, (string Label, string Tooltip)> Texts,
        bool HasRange,
        float MinValue,
        float MaxValue,
        float Step,
        string DisplayMode,
        string DevNotes);
}
