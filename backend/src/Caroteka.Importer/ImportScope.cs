namespace Caroteka.Importer;

internal enum ImportScope
{
    // SRD 5.1 content only (CC-BY-4.0), safe for a public deployment.
    Srd,

    // Everything from the 2014 rules, for a private self-hosted instance.
    Full,
}
