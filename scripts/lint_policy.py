PRODUCT = "Orux"


def architecture(module, dependency):
    """Apply the layer constraints in docs/architecture.md, including transitive references."""
    name = dependency.casefold()
    reason = None
    if name.startswith(("elsa", "orux.elsa")):
        reason = "Use the Orux workflow runtime."
    elif module in {"Orux.Domain", "Orux.Contracts"} and (
        name.startswith(("orux.", "microsoft.aspnetcore", "microsoft.mxc"))
    ):
        reason = "Keep domain rules and public contracts independent."
    elif module == "Orux.Core" and name != "orux.contracts" and name.startswith(
        ("orux.", "elsa", "microsoft.aspnetcore")
    ):
        reason = "Keep Core independent of the workflow runtime, host and adapters."
    elif module == "Orux.Application" and (
        name.startswith(("microsoft.aspnetcore", "microsoft.mxc"))
        or name.startswith("orux.") and name not in {"orux.core", "orux.domain", "orux.contracts"}
    ):
        reason = "Keep application handlers independent of adapters."
    elif module == "Orux.Persistence.Sqlite" and (
        name.startswith("orux.") and name not in {
            "orux.core", "orux.domain", "orux.contracts", "orux.application"
        }
    ):
        reason = "SQLite implements application ports independently of hosting."
    elif module == "Orux.Tools" and name.startswith("orux."):
        allowed = {"orux.core", "orux.contracts"}
        if name not in allowed:
            reason = "Use Core contracts and keep workflow modules independent of other adapters."
    if module != "Orux.AI" and name.startswith(
        ("microsoft.agents.ai", "microsoft.extensions.ai", "openai", "orux.ai", "azure.ai.openai")
    ):
        reason = "Keep inference SDKs in the AI module and its executable."
    if module in {
        "Orux.Domain", "Orux.Contracts", "Orux.Core", "Orux.Application", "Orux.Tools"
    } and name.startswith(
        ("dapper", "microsoft.data.sqlite", "sqlitepclraw", "system.data.sqlite", "elsa.persistence",
         "microsoft.entityframeworkcore", "orux.persistence")
    ):
        reason = "Use Core persistence contracts. The ledger and host own database access."
    if module in {"Orux.Core", "Orux.Persistence.Sqlite"} and name.startswith("microsoft.mxc"):
        reason = "Keep process containment in the tools module."
    if reason:
        return f"{module} references {dependency}. {reason}"


def reference_issue(path, tag, name):
    if path.stem in {"Orux.Domain", "Orux.Contracts"} and tag in {
        "PackageReference", "FrameworkReference", "Reference"
    }:
        return f"Use only the base framework in {path.stem}."
    if tag == "InternalsVisibleTo" and name != "Orux.Tests" and path.parts[0] == "src":
        return "Share production contracts through public APIs."
