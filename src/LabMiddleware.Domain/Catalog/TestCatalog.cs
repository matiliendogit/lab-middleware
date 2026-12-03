namespace LabMiddleware.Domain.Catalog;

/// <summary>
/// Lo que resultó de buscar un código de prueba en el mapeo.
/// </summary>
/// <param name="Test">La prueba mapeada; null si el código no está en el mapeo.</param>
/// <param name="SimilarTestCode">
/// Si el código no está, pero hay uno mapeado que solo difiere en ceros a la izquierda ("15" y "015"), ese código.
/// Es solo una sugerencia para el operador: nunca se asigna por esto (doc 09 §3.2).
/// </param>
public sealed record TestResolution(MappedTest? Test, string? SimilarTestCode)
{
    public bool IsMapped => Test is not null;
}

/// <summary>
/// El mapeo de pruebas de un equipo: de un código de OBX-3 a su determinación del LIS.
/// No decide asignaciones (eso es el cruce, H8): solo dice qué es cada código.
/// </summary>
public sealed class TestCatalog
{
    private readonly Dictionary<string, MappedTest> _testsByCode;

    public TestCatalog(IEnumerable<MappedTest> tests)
    {
        // Comparación ordinal: el código es texto exacto, "015" no es "15" (regla 8 de CLAUDE.md).
        _testsByCode = new Dictionary<string, MappedTest>(StringComparer.Ordinal);
        foreach (MappedTest test in tests)
        {
            _testsByCode.Add(test.TestCode, test);
        }
    }

    public IReadOnlyCollection<MappedTest> Tests => _testsByCode.Values;

    /// <summary>
    /// Busca el código tal como llegó. Un código desconocido no es un error: devuelve "sin mapeo",
    /// y el resultado queda guardado para que el operador decida.
    /// </summary>
    public TestResolution Resolve(string testCode)
    {
        if (_testsByCode.TryGetValue(testCode, out MappedTest? test))
        {
            return new TestResolution(test, SimilarTestCode: null);
        }

        return new TestResolution(Test: null, FindCodeThatDiffersOnlyInLeadingZeros(testCode));
    }

    /// <summary>
    /// Si alguna prueba del mapeo produce esa determinación. Si ninguna, la determinación la hace otro equipo
    /// (doc 06 §8). Las variantes inactivas cuentan: el equipo la puede hacer.
    /// </summary>
    public bool HasTestFor(string practiceCode, string? panelItem)
    {
        foreach (MappedTest test in _testsByCode.Values)
        {
            bool samePractice = test.Determination.PracticeCode == practiceCode;
            bool sameItem = test.Determination.PanelItem == panelItem;
            if (samePractice && sameItem)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Q25: no se sabe si el equipo manda "015" o "15". Si llega uno y está mapeado el otro, se sugiere,
    /// no se asigna. No se deduce nada más del código (un dígito de más, como 9022, no se sugiere).
    /// </summary>
    private string? FindCodeThatDiffersOnlyInLeadingZeros(string testCode)
    {
        string withoutZeros = testCode.TrimStart('0');

        foreach (string mappedCode in _testsByCode.Keys)
        {
            if (mappedCode.TrimStart('0') == withoutZeros)
            {
                return mappedCode;
            }
        }

        return null;
    }
}
