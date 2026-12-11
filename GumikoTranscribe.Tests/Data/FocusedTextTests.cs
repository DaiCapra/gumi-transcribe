using GumikoTranscribe.Data;

namespace GumikoTranscribe.Tests.Data;

public class FocusedTextTests
{
    [Fact]
    public void Drops_Object_Markers()
    {
        Assert.Equal("Copy\nFeedback", FocusedText.Clean("￼\nCopy\n￼\n￼Feedback"));
    }

    [Fact]
    public void Keeps_Paragraph_Breaks()
    {
        Assert.Equal("One.\n\nTwo.", FocusedText.Clean("One.\n\n\n\nTwo."));
    }

    [Fact]
    public void Drops_Zero_Width_Marks()
    {
        Assert.Equal("Hello", FocusedText.Clean("He​llo﻿"));
    }
}
