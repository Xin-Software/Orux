namespace Orux.Core.Storage;

internal abstract class BlockValuesMap
{
    internal abstract object? ReadAssignTypedVariable(string run, string? variableKey);
    internal abstract object? ReadBlockValue(string run, string name);
    internal abstract object? ReadExistingCall(string prior);
    internal abstract object? ReadSetReplyCore(string run);
    internal abstract object? ReadSetReplyCoreValue(string run);
    internal abstract int InsertAssignTypedVariable(string run, string? name, string value);
    internal abstract int InsertPutBlockValue(string run, string name, string? value);
    internal abstract int InsertRun(string run, string? name, string value);
    internal abstract int InsertSaveSelection(string run, string value);
    internal abstract int InsertSetReplyCore(string run, string value);
    internal abstract int InsertSetReplyCoreRun(string run, string value);
}
