/// <summary>
/// Runs work that goes one call deeper for every level of its input on a stack with room for it.
/// </summary>
/// <remarks>
/// <para>
/// Running out of stack ends the process, and nothing can catch it. A thread starts with 1 or 1.5 MB
/// and the caller has used some of it, so an input that nests a few hundred levels is enough. An
/// untrusted one can always do that.
/// </para>
/// <para>
/// The stack is reserved and not used until it is needed, so its size costs nothing. Starting the
/// thread takes about a tenth of a millisecond, which is why small inputs do without.
/// </para>
/// <para>
/// Compiled into Krilla.Html as well, which converts a deeply nested document on one.
/// </para>
/// </remarks>
static class DeepStack
{
    /// <summary>
    /// Over four times what the deepest input there can be was measured to need, which leaves room
    /// for a debug build.
    /// </summary>
    const int size = 64 * 1024 * 1024;

    public static void Run(Action work) =>
        Run(() =>
        {
            work();
            return true;
        });

    public static T Run<T>(Func<T> work)
    {
        // The only thread there is, with whatever stack the application was linked with.
        if (OperatingSystem.IsBrowser())
        {
            return work();
        }

        var result = default(T)!;
        ExceptionDispatchInfo? failure = null;

        var thread = new Thread(
            () =>
            {
                try
                {
                    result = work();
                }
                catch (Exception exception)
                {
                    failure = ExceptionDispatchInfo.Capture(exception);
                }
            },
            size)
        {
            IsBackground = true,
            Name = "Krilla"
        };

        thread.Start();
        thread.Join();

        failure?.Throw();
        return result;
    }
}
