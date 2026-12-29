using System.Reflection.Metadata;

/// <summary>Reads what methods do out of the game's program files, those parts included that the compiler has put elsewhere.</summary>
internal sealed class InsideReader(ProgramFiles game)
{
    public Inside Read(ProgramFile file, MethodDefinitionHandle method)
    {
        var steps = new List<Step>();
        var parts = new Queue<(string Name, MethodDefinitionHandle Method)>([(null, method)]);
        var met = new HashSet<MethodDefinitionHandle> { method };
        while (parts.TryDequeue(out var part))
        {
            if (part.Name != null)
                steps.Add(new Step(Step.Part, part.Name));
            new MethodCode(game, file, part.Method, (name, of) =>
            {
                if (met.Add(of))
                    parts.Enqueue((name, of));
            }).AddTo(steps);
        }
        return new Inside(steps);
    }
}
