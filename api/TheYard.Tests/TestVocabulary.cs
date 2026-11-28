namespace TheYard.Tests;

/// <summary>The code's starter vocabulary, built once, for the tests that hand a vocabulary to a rule or a store.</summary>
internal static class TestVocabulary
{
    /// <summary>KeywordRules.Starter(): the topics, keywords and synonyms the blog shipped with.</summary>
    public static readonly BlogVocabulary Starter = KeywordRules.Starter();
}
