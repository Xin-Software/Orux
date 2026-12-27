namespace Orux.Core.Storage;

/// <summary>Defines storage operations for block values.</summary>
public abstract class BlockValuesMap
{
    /// <summary>Reads block values data for assign typed variable.</summary>
    public abstract object? ReadAssignTypedVariable(string run, string? variableKey);
    /// <summary>Reads block values data for block value.</summary>
    public abstract object? ReadBlockValue(string run, string name);
    /// <summary>Reads block values data for existing call.</summary>
    public abstract object? ReadExistingCall(string prior);
    /// <summary>Reads block values data for set reply core.</summary>
    public abstract object? ReadSetReplyCore(string run);
    /// <summary>Reads block values data for set reply core value.</summary>
    public abstract object? ReadSetReplyCoreValue(string run);
    /// <summary>Inserts block values data for assign typed variable.</summary>
    public abstract int InsertAssignTypedVariable(string run, string? name, string value);
    /// <summary>Inserts block values data for put block value.</summary>
    public abstract int InsertPutBlockValue(string run, string name, string? value);
    /// <summary>Inserts block values data for run.</summary>
    public abstract int InsertRun(string run, string? name, string value);
    /// <summary>Inserts block values data for save selection.</summary>
    public abstract int InsertSaveSelection(string run, string value);
    /// <summary>Inserts block values data for set reply core.</summary>
    public abstract int InsertSetReplyCore(string run, string value);
    /// <summary>Inserts block values data for set reply core run.</summary>
    public abstract int InsertSetReplyCoreRun(string run, string value);
}
