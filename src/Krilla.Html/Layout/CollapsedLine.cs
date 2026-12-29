/// <summary>
/// One resolved grid line, ready to paint.
/// </summary>
/// <param name="Bounds">The rectangle the line fills.</param>
/// <param name="IsUpright">Whether it runs down between two columns.</param>
/// <param name="Color">Its colour.</param>
/// <param name="Style">How it is drawn.</param>
/// <param name="Alpha">
/// How opaque it is, from <c>rgba()</c>. Beside the colour rather than in it, because
/// <see cref="Krilla.Color"/> has no fourth channel.
/// </param>
sealed record CollapsedLine(Rect Bounds, bool IsUpright, Color Color, BorderStyleKind Style, float Alpha);
