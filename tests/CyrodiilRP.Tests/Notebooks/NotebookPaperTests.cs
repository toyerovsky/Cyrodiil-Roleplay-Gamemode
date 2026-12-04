using CyrodiilRP.Server;
using CyrodiilRP.Server.Notebooks;

namespace CyrodiilRP.Tests.Notebooks;

public sealed class NotebookPaperTests
{
    [Fact]
    public void A_first_text_is_written_freely_and_counts_its_letters()
        => Assert.Equal(new NotebookChange(Written: 14, Scratched: 0, ChangesPicture: false), NotebookRules.CompareAsPaper("", "Jakben owes\n1500"));

    [Fact]
    public void Forging_a_sum_scratches_the_old_digits_and_writes_into_the_gap()
        => Assert.Equal(new NotebookChange(Written: 1, Scratched: 2, ChangesPicture: false),
            NotebookRules.CompareAsPaper("1500 due to the house", " 900 due to the house"));

    [Fact]
    public void Writing_over_a_letter_scratches_it_and_writes_the_new_one()
        => Assert.Equal(new NotebookChange(Written: 1, Scratched: 1, ChangesPicture: false), NotebookRules.CompareAsPaper("1500 gold", "1900 gold"));

    [Fact]
    public void Adding_after_the_end_only_writes()
        => Assert.Equal(new NotebookChange(Written: 4, Scratched: 0, ChangesPicture: false), NotebookRules.CompareAsPaper("Paid", "Paid\nPaid"));

    [Fact]
    public void Scratching_the_last_words_off_leaves_blanks_the_end_is_trimmed_of()
        => Assert.Equal(new NotebookChange(Written: 0, Scratched: 4, ChangesPicture: false), NotebookRules.CompareAsPaper("Owes 1500", "Owes"));

    [Fact]
    public void Nothing_changed_is_nothing_written_or_scratched()
        => Assert.Equal(new NotebookChange(0, 0, ChangesPicture: false), NotebookRules.CompareAsPaper("Same text", "Same text"));

    [Fact]
    public void Moving_a_word_to_a_new_line_scratches_it_off_its_line_and_writes_it_again()
    {
        Assert.Equal(new NotebookChange(Written: 3, Scratched: 3, ChangesPicture: false), NotebookRules.CompareAsPaper("one two", "one\ntwo"));
        Assert.Equal(new NotebookChange(Written: 3, Scratched: 3, ChangesPicture: false), NotebookRules.CompareAsPaper("one\ntwo", "one two"));
    }

    [Fact]
    public void A_picture_is_scratched_out_whole_as_one_scratch_and_keeps_its_room()
    {
        Assert.Equal(new NotebookChange(Written: 0, Scratched: 1, ChangesPicture: false),
            NotebookRules.CompareAsPaper("Wanted\n\t{picture:knight-painting}\nGray Fox", "Wanted\n\t{scratch:knight-painting}\nGray Fox"));
        Assert.Equal("\t{scratch:knight-painting}", NotebookRules.Scratched("\t{picture:knight-painting}"));
    }

    [Theory]
    [InlineData("{picture:knight-painting}", "")]
    [InlineData("{picture:knight-painting}", "\u2003\u2003\u2003")]
    [InlineData("{picture:knight-painting}", "{picture:spell-fire}")]
    [InlineData("{picture:knight-painting}", "{picture:knight-painting} and more")]
    [InlineData("{scratch:knight-painting}", "{picture:knight-painting}")]
    [InlineData("{scratch:knight-painting}", "Written in its room")]
    public void A_picture_or_its_room_changes_no_other_way(string kept, string next)
        => Assert.True(NotebookRules.CompareAsPaper("Title\n" + kept + "\nend", "Title\n" + next + "\nend").ChangesPicture);

    [Fact]
    public void Writing_a_picture_onto_a_blank_line_is_writing_its_letters()
        => Assert.Equal(new NotebookChange(Written: 20, Scratched: 0, ChangesPicture: false),
            NotebookRules.CompareAsPaper("a\n\nb", "a\n{picture:spell-fire}\nb"));

    [Fact]
    public void Squeezing_a_letter_into_a_line_rewrites_what_follows_on_it_scratching_each_letter_it_moves()
        => Assert.Equal(new NotebookChange(Written: 4, Scratched: 3, ChangesPicture: false), NotebookRules.CompareAsPaper("1500 due", "15000 due"));

    [Fact]
    public void Wiping_a_whole_book_at_once_scratches_more_than_one_writing_may()
    {
        var kept = string.Join('\n', Enumerable.Repeat("Ra'Jirr owes 35 gold", 3));
        var wiped = string.Join('\n', Enumerable.Repeat(new string(' ', 20), 3));

        var change = NotebookRules.CompareAsPaper(kept, wiped);

        Assert.False(change.ChangesPicture);
        Assert.True(change.Scratched > new NotebookSettings().MaxScratches);
    }

    [Fact]
    public void A_scratched_letter_is_marked_with_an_em_space_whatever_blank_the_page_sent()
    {
        Assert.Equal(' ', NotebookRules.ScratchMark);
        Assert.Equal(" 900 due to the house", NotebookRules.MarkScratches("1500 due to the house", " 900 due to the house"));
        Assert.Equal("a b\nc ", NotebookRules.MarkScratches("a b\ncd", "a b\nc "));
        Assert.Equal("new text", NotebookRules.MarkScratches("", "new text"));
    }

    [Fact]
    public void Writing_into_a_scratch_mark_or_a_space_needs_no_scratching()
        => Assert.Equal(new NotebookChange(Written: 2, Scratched: 0, ChangesPicture: false),
            NotebookRules.CompareAsPaper("a b c", "aXbYc"));

    [Fact]
    public void A_scratch_limit_below_one_stops_the_mod_at_start()
        => Assert.Throws<InvalidOperationException>(new NotebookSettings { MaxScratches = 0 }.Check);
}
