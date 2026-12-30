/// <summary>What says how tall a box is.</summary>
enum HeightSource
{
    /// <summary>What is in it.</summary>
    Content,

    /// <summary>Something that only says how tall it is at least, so it can be taller for what is in it.</summary>
    Least,

    /// <summary>Something else, whatever is in it.</summary>
    Given
}
