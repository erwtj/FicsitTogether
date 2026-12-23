using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using YDotNet.Document.Transactions;
using YDotNet.Infrastructure;

namespace FicsitTogether.Core.Collaboration.Yjs;

/// <summary>
/// Tells whether a document is waiting for an earlier message. The native library knows, but YDotNet does not have a
/// method for it. The versions of both packages are fixed, and <c>ProjectDocumentTests</c> fails if this stops working.
/// </summary>
internal static partial class YjsPending
{
    public static bool HasPendingUpdates(this Transaction transaction)
    {
        var handle = GetHandle(transaction);

        var update = ytransaction_pending_update(handle);
        if (update != 0) ypending_update_destroy(update);

        var deletions = ytransaction_pending_ds(handle);
        if (deletions != 0) ydelete_set_destroy(deletions);

        return update != 0 || deletions != 0;
    }

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_Handle")]
    private static extern nint GetHandle(UnmanagedResource resource);

    [LibraryImport("yrs")]
    private static partial nint ytransaction_pending_update(nint transaction);

    [LibraryImport("yrs")]
    private static partial void ypending_update_destroy(nint update);

    [LibraryImport("yrs")]
    private static partial nint ytransaction_pending_ds(nint transaction);

    [LibraryImport("yrs")]
    private static partial void ydelete_set_destroy(nint deletions);
}
