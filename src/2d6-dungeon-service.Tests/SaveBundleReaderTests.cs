using System.Text;
using System.Text.Json.Nodes;
using c5m._2d6Dungeon;
using c5m._2d6Dungeon.Game;
using static _2d6_dungeon_service.Tests.SaveFileKit;

namespace _2d6_dungeon_service.Tests;

/// <summary>
/// Every rule of the import validation (#286, design section 1): the message of each rejection is checked word for word,
/// because it is shown to the player, and so is the order the rules apply in.
/// </summary>
public class SaveBundleReaderTests
{
    private static string Name(int length) => new('n', length);

    private static JsonObject WithAdventure(Adventure game, int adventurerRef = 0) =>
        Envelope(adventures: new JsonArray(AdventureEntry(adventurerRef, game)));

    #region == Size, encoding and JSON =====

    [Fact]
    public void AFileOfExactlyTheLimit_IsRead_AndOneByteMoreIsRejectedBeforeItIsParsed()
    {
        var bytes = Bytes(OneAdventurer());
        var padded = new byte[SaveBundleReader.MaxFileBytes];
        Array.Fill(padded, (byte)' ');
        bytes.CopyTo(padded, 0);

        Assert.Single(SaveBundleReader.Read(padded).Adventurers);

        // Not even JSON, so only the size can have rejected it
        var tooLarge = new byte[SaveBundleReader.MaxFileBytes + 1];
        var ex = Rejected(tooLarge);
        Assert.Equal("The file is larger than 20 MB, so it is not a 2d6 Dungeon save file." + NothingImported, ex.Message);
    }

    [Fact]
    public async Task ReadAsync_StopsAtTheLimit_ForSeekableAndForwardOnlyStreams()
    {
        var seekable = new MemoryStream(new byte[SaveBundleReader.MaxFileBytes + 1]);
        var ex = await Assert.ThrowsAsync<SaveFileException>(() => SaveBundleReader.ReadAsync(seekable));
        Assert.StartsWith("The file is larger than 20 MB", ex.Message);

        // A stream of 30 MB that cannot report its length: reading must stop soon after 20 MB, not take all of it
        var forwardOnly = new ForwardOnlyStream(new byte[SaveBundleReader.MaxFileBytes + 10_000_000]);
        ex = await Assert.ThrowsAsync<SaveFileException>(() => SaveBundleReader.ReadAsync(forwardOnly));
        Assert.StartsWith("The file is larger than 20 MB", ex.Message);
        Assert.True(forwardOnly.BytesRead <= SaveBundleReader.MaxFileBytes + 2 * 81920, $"reading did not stop once the limit was passed ({forwardOnly.BytesRead} bytes read)");

        var good = new ForwardOnlyStream(Bytes(OneAdventurer()));
        Assert.Single((await SaveBundleReader.ReadAsync(good)).Adventurers);
    }

    [Fact]
    public void AByteOrderMark_IsToleratedOnRead()
    {
        var withBom = new byte[] { 0xEF, 0xBB, 0xBF }.Concat(Bytes(OneAdventurer())).ToArray();

        Assert.Single(SaveBundleReader.Read(withBom).Adventurers);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("{\"format\":")]
    [InlineData("{} trailing")]
    public void TextThatIsNotJson_IsRejected(string text)
    {
        var ex = Rejected(Encoding.UTF8.GetBytes(text));

        Assert.Equal("The file is not valid JSON, so it is not a 2d6 Dungeon save file." + NothingImported, ex.Message);
    }

    [Fact]
    public void BinaryData_AndUtf16Text_AreNotValidJson()
    {
        Assert.StartsWith("The file is not valid JSON", Rejected(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A }).Message);
        Assert.StartsWith("The file is not valid JSON", Rejected(Encoding.Unicode.GetBytes(OneAdventurer().ToJsonString())).Message);
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("\"text\"")]
    [InlineData("12")]
    [InlineData("null")]
    public void AJsonValueThatIsNotAnObject_IsRejected(string text)
    {
        var ex = Rejected(Encoding.UTF8.GetBytes(text));

        Assert.Equal("This is not a 2d6 Dungeon save file: the file does not hold a JSON object." + NothingImported, ex.Message);
    }

    #endregion

    #region == Format and version =====

    [Theory]
    [InlineData("{\"formatVersion\":1}")]
    [InlineData("{\"format\":null,\"formatVersion\":1}")]
    [InlineData("{\"format\":5,\"formatVersion\":1}")]
    [InlineData("{\"format\":\"2d6-dungeon-save \",\"formatVersion\":1}")]
    [InlineData("{\"format\":\"2D6-DUNGEON-SAVE\",\"formatVersion\":1}")]
    [InlineData("{\"format\":\"other\",\"formatVersion\":1}")]
    public void AnotherFormat_IsRejected_ExactMatchOnly(string text)
    {
        var ex = Rejected(Encoding.UTF8.GetBytes(text));

        Assert.Equal("This is not a 2d6 Dungeon save file: its \"format\" is not \"2d6-dungeon-save\"." + NothingImported, ex.Message);
    }

    [Theory]
    [InlineData("")]
    [InlineData(",\"formatVersion\":null")]
    [InlineData(",\"formatVersion\":0")]
    [InlineData(",\"formatVersion\":-1")]
    [InlineData(",\"formatVersion\":\"1\"")]
    [InlineData(",\"formatVersion\":1.5")]
    [InlineData(",\"formatVersion\":true")]
    [InlineData(",\"formatVersion\":1e40")]
    public void AMissingOrInvalidFormatVersion_IsRejected(string member)
    {
        var text = "{\"format\":\"2d6-dungeon-save\"" + member + "}";

        var ex = Rejected(Encoding.UTF8.GetBytes(text));

        Assert.Equal("The file has no valid \"formatVersion\" (a whole number, 1 or more)." + NothingImported, ex.Message);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4000000000L)]
    public void ANewerFormatVersion_IsRejectedWithItsOwnMessage(long version)
    {
        var file = OneAdventurer();
        file["formatVersion"] = version;

        AssertRejected(file,
            $"This file was written by a newer version of the app (file format version {version}; this version reads up to 1). Update the app to import it." + NothingImported);
    }

    [Fact]
    public void TheFormatIsCheckedBeforeTheVersion_AndTheVersionBeforeTheContent()
    {
        var wrongBoth = OneAdventurer();
        wrongBoth["format"] = "other";
        wrongBoth["formatVersion"] = 9;
        Assert.Contains("its \"format\" is not", Rejected(wrongBoth).Message);

        var newerAndBroken = Envelope(new JsonArray(JsonValue.Create<string?>(null)));
        newerAndBroken["formatVersion"] = 2;
        Assert.Contains("written by a newer version of the app (file format version 2", Rejected(newerAndBroken).Message);
    }

    #endregion

    #region == Members and entries =====

    [Fact]
    public void AFileWithNoRecords_IsRejected_WhateverShapeTheEmptyListsHave()
    {
        const string message = "The file holds no adventurers and no adventures." + NothingImported;

        AssertRejected(Envelope(), message);
        AssertRejected(Envelope(new JsonArray()), message);
        AssertRejected(Envelope(adventures: new JsonArray()), message);
        AssertRejected(Envelope(new JsonArray(), new JsonArray()), message);
    }

    [Theory]
    [InlineData("adventurers")]
    [InlineData("adventures")]
    public void AMemberThatIsNotAList_IsRejected_NullIncluded(string member)
    {
        foreach (var value in new JsonNode?[] { null, JsonValue.Create("text"), JsonValue.Create(3), new JsonObject() })
        {
            var file = OneAdventurer();
            file[member] = value;

            AssertRejected(file, $"The \"{member}\" member of the file is not a list." + NothingImported);
        }
    }

    [Fact]
    public void ANullEntryOrOneThatIsNotAnObject_IsRejected_WithItsPosition()
    {
        var first = Envelope(new JsonArray(JsonValue.Create<string?>(null)));
        AssertRejected(first, "Entry 1 of \"adventurers\" is not an object." + NothingImported);

        var third = Envelope(new JsonArray(AdventurerEntry(1, Hero()), AdventurerEntry(2, Hero()), JsonValue.Create(5)));
        AssertRejected(third, "Entry 3 of \"adventurers\" is not an object." + NothingImported);

        var adventures = Envelope(adventures: new JsonArray(AdventureEntry(0, Game()), JsonValue.Create("x")));
        AssertRejected(adventures, "Entry 2 of \"adventures\" is not an object." + NothingImported);
    }

    [Fact]
    public void AMissingAdventuresMember_IsAnEmptyList_AndSoIsAMissingAdventurersMember()
    {
        var onlyAdventurers = Envelope(new JsonArray(AdventurerEntry(1, Hero())));
        var bundle = SaveBundleReader.Read(Bytes(onlyAdventurers));
        Assert.Single(bundle.Adventurers);
        Assert.Empty(bundle.Adventures);

        var onlyAdventures = WithAdventure(Game());
        bundle = SaveBundleReader.Read(Bytes(onlyAdventures));
        Assert.Single(bundle.Adventures);
        Assert.Single(bundle.Adventurers); // created for the unlinked adventure
    }

    #endregion

    #region == Adventurer entries =====

    [Theory]
    [InlineData("missing")]
    [InlineData("null")]
    [InlineData("text")]
    [InlineData("fraction")]
    [InlineData("big")]
    public void AnAdventurerWithoutAUsableRef_IsRejected(string case_)
    {
        var entry = AdventurerEntry(1, Hero("Zed"));
        switch (case_)
        {
            case "missing": entry.Remove("ref"); break;
            case "null": entry["ref"] = null; break;
            case "text": entry["ref"] = "1"; break;
            case "fraction": entry["ref"] = 1.5; break;
            case "big": entry["ref"] = 3000000000L; break;
        }

        AssertRejected(Envelope(new JsonArray(entry)), "Adventurer 1 ('Zed') has no valid \"ref\" (a whole number)." + NothingImported);
    }

    [Fact]
    public void ADuplicateAdventurerRef_IsRejected_NamingTheSecondEntry()
    {
        var file = Envelope(new JsonArray(AdventurerEntry(7, Hero("A")), AdventurerEntry(8, Hero("B")), AdventurerEntry(7, Hero("C"))));

        AssertRejected(file, "Adventurer 3 ('C') has the same \"ref\" (7) as another adventurer." + NothingImported);
    }

    [Fact]
    public void ARefOfZeroOrANegativeRef_IsAllowedAndUnique()
    {
        var file = Envelope(new JsonArray(AdventurerEntry(0, Hero("A")), AdventurerEntry(-4, Hero("B"))));

        Assert.Equal(2, SaveBundleReader.Read(Bytes(file)).Adventurers.Count);
    }

    [Theory]
    [InlineData(255, true)]
    [InlineData(256, false)]
    public void TheNameOfAnAdventurerEntry_IsLimitedTo255Characters(int length, bool accepted)
    {
        var entry = AdventurerEntry(1, Hero("Short"), Name(length));
        var file = Envelope(new JsonArray(entry));

        if (accepted)
            Assert.Single(SaveBundleReader.Read(Bytes(file)).Adventurers);
        else
            Assert.Equal("Adventurer 1 ('" + Name(40) + "...') has a name longer than 255 characters." + NothingImported, Rejected(file).Message);
    }

    [Theory]
    [InlineData(255, true)]
    [InlineData(256, false)]
    public void TheNameInsideTheBlobOfAnAdventurer_IsLimitedTo255Characters(int length, bool accepted)
    {
        var file = Envelope(new JsonArray(AdventurerEntry(1, Hero(Name(length)), "Short")));

        if (accepted)
            Assert.Equal(length, SaveBundleReader.Read(Bytes(file)).Adventurers[0].Character.Name.Length);
        else
            Assert.Equal("Adventurer 1 ('Short') has a name longer than 255 characters." + NothingImported, Rejected(file).Message);
    }

    [Fact]
    public void AMissingOrNullAdventurerName_IsAllowed_AndTheLabelUsesThePosition()
    {
        var entry = AdventurerEntry(1, Hero("Blobname"));
        entry.Remove("name");
        var file = Envelope(new JsonArray(entry));
        Assert.Equal("Blobname", SaveBundleReader.Read(Bytes(file)).Adventurers[0].Character.Name);

        // A broken record is named by position when the entry has no name
        entry["serialiazedObj"] = "";
        Assert.Equal("Adventurer 1 has no \"serialiazedObj\" (its save data)." + NothingImported, Rejected(file).Message);
    }

    [Fact]
    public void ANameThatIsNotText_IsRejected()
    {
        var entry = AdventurerEntry(1, Hero("A"));
        entry["name"] = 5;

        AssertRejected(Envelope(new JsonArray(entry)), "Adventurer 1 has a \"name\" that is not text." + NothingImported);
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("null")]
    [InlineData("empty")]
    [InlineData("number")]
    public void AnAdventurerWithoutSaveData_IsRejected(string case_)
    {
        var entry = AdventurerEntry(1, Hero("Zed"));
        switch (case_)
        {
            case "missing": entry.Remove("serialiazedObj"); break;
            case "null": entry["serialiazedObj"] = null; break;
            case "empty": entry["serialiazedObj"] = ""; break;
            case "number": entry["serialiazedObj"] = 12; break;
        }

        AssertRejected(Envelope(new JsonArray(entry)), "Adventurer 1 ('Zed') has no \"serialiazedObj\" (its save data)." + NothingImported);
    }

    [Fact]
    public void AnAdventurerBlobThatIsNotBase64_IsRejected()
    {
        var file = Envelope(new JsonArray(RawAdventurerEntry(1, "!!not base64!!")));

        AssertRejected(file, "Adventurer 1 ('Raw') has save data that is not valid Base64." + NothingImported);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("null")]
    [InlineData("[1,2]")]
    [InlineData("{\"Level\":\"high\"}")]
    [InlineData("{\"SchemaVersion\":\"x\"}")]
    public void AnAdventurerBlobThatIsNotASave_IsRejectedWithoutAStackTrace(string json)
    {
        var file = Envelope(new JsonArray(RawAdventurerEntry(1, SaveSamples.Blob(json))));

        AssertRejected(file, "Adventurer 1 ('Raw') has save data that cannot be read." + NothingImported);
    }

    [Fact]
    public void ANewerSchemaVersionOfAnAdventurerBlob_IsRejectedWithItsOwnMessage()
    {
        var blob = BlobWith(Hero(), node => { node["SchemaVersion"] = 2; return node; });
        var file = Envelope(new JsonArray(RawAdventurerEntry(1, blob)));

        AssertRejected(file,
            "Adventurer 1 ('Raw') was saved by a newer version of the app (save data version 2; this version reads up to 1). Update the app to import it." + NothingImported);
    }

    [Fact]
    public void ASchemaVersionOfOne_IsReadAsCurrent()
    {
        var blob = BlobWith(Hero("Current"), node => { node["SchemaVersion"] = 1; return node; });

        var bundle = SaveBundleReader.Read(Bytes(Envelope(new JsonArray(RawAdventurerEntry(1, blob)))));

        Assert.Equal("Current", bundle.Adventurers[0].Character.Name);
    }

    #endregion

    #region == Adventure entries =====

    [Theory]
    [InlineData(255, true)]
    [InlineData(256, false)]
    public void TheNameOfAnAdventureEntry_IsLimitedTo255Characters(int length, bool accepted)
    {
        var file = Envelope(adventures: new JsonArray(AdventureEntry(0, Game("Short"), name: Name(length))));

        if (accepted)
            Assert.Single(SaveBundleReader.Read(Bytes(file)).Adventures);
        else
            Assert.Equal("Adventure 1 ('" + Name(40) + "...') has a name longer than 255 characters." + NothingImported, Rejected(file).Message);
    }

    [Theory]
    [InlineData(255, true)]
    [InlineData(256, false)]
    public void TheNameInsideTheBlobOfAnAdventure_IsLimitedTo255Characters(int length, bool accepted)
    {
        var file = Envelope(adventures: new JsonArray(AdventureEntry(0, Game(Name(length)), name: "Short")));

        if (accepted)
            Assert.Single(SaveBundleReader.Read(Bytes(file)).Adventures);
        else
            Assert.Equal("Adventure 1 ('Short') has a name longer than 255 characters." + NothingImported, Rejected(file).Message);
    }

    [Theory]
    [InlineData(255, true)]
    [InlineData(256, false)]
    public void TheNameOfTheAdventurerInsideAnAdventureBlob_IsLimitedTo255Characters(int length, bool accepted)
    {
        var file = WithAdventure(Game("Quest", Hero(Name(length))));

        if (accepted)
            Assert.Single(SaveBundleReader.Read(Bytes(file)).Adventures);
        else
            Assert.Equal("Adventure 1 ('Quest') has a name longer than 255 characters." + NothingImported, Rejected(file).Message);
    }

    [Theory]
    [InlineData(50, true)]
    [InlineData(51, false)]
    public void TheSavedDate_IsLimitedTo50Characters(int length, bool accepted)
    {
        var date = new string('2', length);
        var file = Envelope(adventures: new JsonArray(AdventureEntry(0, Game("Dated"), date)));

        if (accepted)
            Assert.Equal(date, SaveBundleReader.Read(Bytes(file)).Adventures[0].LastSavedDateTime);
        else
            Assert.Equal("Adventure 1 ('Dated') has a \"last_saved_datetime\" longer than 50 characters." + NothingImported, Rejected(file).Message);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void AMissingOrEmptySavedDate_BecomesNow_AndAGivenDateIsKept(string? date)
    {
        var entry = AdventureEntry(0, Game(), date);
        if (date is null)
            entry.Remove("last_saved_datetime");

        var before = SaveTimestamp.Now();
        var bundle = SaveBundleReader.Read(Bytes(Envelope(adventures: new JsonArray(entry))));
        var after = SaveTimestamp.Now();

        Assert.InRange(string.CompareOrdinal(bundle.Adventures[0].LastSavedDateTime, before), 0, int.MaxValue);
        Assert.InRange(string.CompareOrdinal(bundle.Adventures[0].LastSavedDateTime, after), int.MinValue, 0);
        Assert.Matches(@"^\d{4}-\d{2}-\d{2} \d{2}:\d{2}$", bundle.Adventures[0].LastSavedDateTime);

        var kept = AdventureEntry(0, Game(), "yesterday, around tea");
        Assert.Equal("yesterday, around tea", SaveBundleReader.Read(Bytes(Envelope(adventures: new JsonArray(kept)))).Adventures[0].LastSavedDateTime);
    }

    [Fact]
    public void ADateThatIsNotText_IsRejected()
    {
        var entry = AdventureEntry(0, Game("Dated"));
        entry["last_saved_datetime"] = 20210304;

        AssertRejected(Envelope(adventures: new JsonArray(entry)), "Adventure 1 ('Dated') has a \"last_saved_datetime\" that is not text." + NothingImported);
    }

    [Theory]
    [InlineData("text")]
    [InlineData("fraction")]
    [InlineData("big")]
    [InlineData("object")]
    public void AnAdventurerRefOfAnAdventure_ThatIsNotAWholeNumber_IsRejected(string case_)
    {
        var entry = AdventureEntry(0, Game("Quest"));
        entry["adventurerRef"] = case_ switch
        {
            "text" => "1",
            "fraction" => 1.5,
            "big" => 3000000000L,
            _ => new JsonObject()
        };

        AssertRejected(Envelope(adventures: new JsonArray(entry)), "Adventure 1 ('Quest') has an invalid \"adventurerRef\" (a whole number)." + NothingImported);
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("null")]
    [InlineData("zero")]
    [InlineData("unknown")]
    public void AnAdventureWithoutAnAdventurerInTheFile_GetsOneNewAdventurer_NeverMatchedByName(string case_)
    {
        var entry = AdventureEntry(0, Game("Quest", Hero("Same Name")));
        switch (case_)
        {
            case "missing": entry.Remove("adventurerRef"); break;
            case "null": entry["adventurerRef"] = null; break;
            case "unknown": entry["adventurerRef"] = 99; break;
        }

        // An adventurer of the same name, with another ref, must not be matched
        var file = Envelope(new JsonArray(AdventurerEntry(1, Hero("Same Name"))), new JsonArray(entry));
        var bundle = SaveBundleReader.Read(Bytes(file));

        Assert.Equal(2, bundle.Adventurers.Count);
        var created = bundle.Adventurers[1];
        Assert.Equal(created.Ref, bundle.Adventures[0].AdventurerRef);
        Assert.NotEqual(1, created.Ref);
        Assert.Equal(2, bundle.Adventurers.Select(a => a.Ref).Distinct().Count());
    }

    [Fact]
    public void TwoUnlinkedAdventures_GetOneAdventurerEach_EvenWhenTheyAreTheSameCharacter()
    {
        var hero = Hero("Twin");
        var file = Envelope(adventures: new JsonArray(AdventureEntry(0, Game("One", hero)), AdventureEntry(0, Game("Two", hero))));

        var bundle = SaveBundleReader.Read(Bytes(file));

        Assert.Equal(2, bundle.Adventurers.Count);
        Assert.NotEqual(bundle.Adventures[0].AdventurerRef, bundle.Adventures[1].AdventurerRef);
        Assert.NotSame(bundle.Adventurers[0].Character, bundle.Adventurers[1].Character);
    }

    [Fact]
    public void ALinkedAdventure_SharesItsAdventurerWithTheOthersLinkedToIt()
    {
        var file = Envelope(
            new JsonArray(AdventurerEntry(5, Hero("Shared"))),
            new JsonArray(AdventureEntry(5, Game("One")), AdventureEntry(5, Game("Two"))));

        var bundle = SaveBundleReader.Read(Bytes(file));

        Assert.Single(bundle.Adventurers);
        Assert.All(bundle.Adventures, a => Assert.Equal(5, a.AdventurerRef));
    }

    [Fact]
    public void ACreatedAdventurerRef_NeverClashesWithARefOfTheFile()
    {
        var file = Envelope(
            new JsonArray(AdventurerEntry(2, Hero("A")), AdventurerEntry(3, Hero("B"))),
            new JsonArray(AdventureEntry(0, Game("One")), AdventureEntry(0, Game("Two"))));

        var refs = SaveBundleReader.Read(Bytes(file)).Adventurers.Select(a => a.Ref).ToList();

        Assert.Equal(4, refs.Count);
        Assert.Equal(4, refs.Distinct().Count());
    }

    [Fact]
    public void AnAdventureWithoutSaveData_OrWithABrokenBlob_IsRejected()
    {
        var empty = AdventureEntry(0, Game("Quest"));
        empty["serialiazedObj"] = "";
        AssertRejected(Envelope(adventures: new JsonArray(empty)), "Adventure 1 ('Quest') has no \"serialiazedObj\" (its save data)." + NothingImported);

        AssertRejected(Envelope(adventures: new JsonArray(RawAdventureEntry(0, "%%%"))),
            "Adventure 1 ('Raw') has save data that is not valid Base64." + NothingImported);

        AssertRejected(Envelope(adventures: new JsonArray(RawAdventureEntry(0, SaveSamples.Blob("[]")))),
            "Adventure 1 ('Raw') has save data that cannot be read." + NothingImported);

        AssertRejected(Envelope(adventures: new JsonArray(RawAdventureEntry(0, SaveSamples.Blob("null")))),
            "Adventure 1 ('Raw') has save data that cannot be read." + NothingImported);
    }

    [Theory]
    [InlineData("Adventurer", "adventurer")]
    [InlineData("Dungeon", "dungeon")]
    public void AnAdventureBlobWithoutItsAdventurerOrDungeon_IsRejected(string member, string word)
    {
        var blob = BlobWith(Game("Quest"), node => { node[member] = null; return node; });
        var file = Envelope(adventures: new JsonArray(RawAdventureEntry(0, blob)));

        AssertRejected(file, $"Adventure 1 ('Raw') has save data without its {word}." + NothingImported);
    }

    [Fact]
    public void ANewerSchemaVersionOfAnAdventureBlob_IsRejected_NamingTheAdventure()
    {
        var blob = BlobWith(Game("Quest"), node => { node["SchemaVersion"] = 2; return node; });
        var file = Envelope(adventures: new JsonArray(AdventureEntry(0, Game("First")), RawAdventureEntry(0, blob)));

        AssertRejected(file,
            "Adventure 2 ('Raw') was saved by a newer version of the app (save data version 2; this version reads up to 1). Update the app to import it." + NothingImported);
    }

    #endregion

    #region == Order of the rules =====

    [Fact]
    public void AdventurersAreCheckedBeforeAdventures_AndEntriesInFileOrder()
    {
        var badAdventure = RawAdventureEntry(0, "%%%");
        var badAdventurer = RawAdventurerEntry(1, "###");
        var file = Envelope(new JsonArray(badAdventurer), new JsonArray(badAdventure));
        Assert.StartsWith("Adventurer 1", Rejected(file).Message);

        var twoBad = Envelope(new JsonArray(AdventurerEntry(1, Hero("Fine")), RawAdventurerEntry(2, "###"), RawAdventurerEntry(3, "###")));
        Assert.StartsWith("Adventurer 2", Rejected(twoBad).Message);
    }

    [Fact]
    public void ListShapeIsCheckedBeforeEntryContents_AndEmptyBeforeNothing()
    {
        // "adventurers" is checked for shape, then "adventures"; a bad entry in adventurers never gets reached
        var file = Envelope(new JsonArray(RawAdventurerEntry(1, "###")));
        file["adventures"] = "text";
        Assert.StartsWith("The \"adventures\" member", Rejected(file).Message);

        // A null entry is reported before the file is called empty
        var nullEntry = Envelope(new JsonArray(JsonValue.Create<string?>(null)), new JsonArray());
        Assert.StartsWith("Entry 1 of \"adventurers\"", Rejected(nullEntry).Message);
    }

    [Fact]
    public void WithinAnAdventurer_TheRefComesFirst_ThenDuplicates_ThenNames_ThenTheBlob()
    {
        // Duplicate ref wins over a bad blob on the same entry
        var duplicate = RawAdventurerEntry(1, "###");
        var file = Envelope(new JsonArray(AdventurerEntry(1, Hero("A")), duplicate));
        Assert.Contains("has the same \"ref\" (1)", Rejected(file).Message);

        // A missing ref wins over everything else
        var noRef = RawAdventurerEntry(1, "###");
        noRef.Remove("ref");
        Assert.Contains("no valid \"ref\"", Rejected(Envelope(new JsonArray(noRef))).Message);

        // A name that is too long wins over an unreadable blob
        var longName = RawAdventurerEntry(1, "###");
        longName["name"] = Name(300);
        Assert.Contains("name longer than 255", Rejected(Envelope(new JsonArray(longName))).Message);

        // A missing blob is reported before the blob is decoded
        var noBlob = RawAdventurerEntry(1, "###");
        noBlob.Remove("serialiazedObj");
        Assert.Contains("has no \"serialiazedObj\"", Rejected(Envelope(new JsonArray(noBlob))).Message);
    }

    [Fact]
    public void WithinAnAdventure_TheRefComesFirst_ThenTheDate_ThenTheEnvelopeName_ThenTheBlob()
    {
        var badRef = RawAdventureEntry(0, "###");
        badRef["adventurerRef"] = "x";
        badRef["last_saved_datetime"] = new string('d', 80);
        badRef["name"] = Name(300);
        Assert.Contains("invalid \"adventurerRef\"", Rejected(Envelope(adventures: new JsonArray(badRef))).Message);

        var badDate = RawAdventureEntry(0, "###");
        badDate["last_saved_datetime"] = new string('d', 80);
        badDate["name"] = Name(300);
        Assert.Contains("\"last_saved_datetime\" longer than 50", Rejected(Envelope(adventures: new JsonArray(badDate))).Message);

        var badName = RawAdventureEntry(0, "###");
        badName["name"] = Name(300);
        Assert.Contains("name longer than 255", Rejected(Envelope(adventures: new JsonArray(badName))).Message);
    }

    [Fact]
    public void ANewerSchemaVersion_IsReportedInPlaceOfTheOtherBlobProblems_OfThatEntry()
    {
        // The version check comes before the data is read into the types, so a newer shape never reaches them
        var blob = BlobWith(Hero(), node => { node["SchemaVersion"] = 7; node["Level"] = "a future shape"; return node; });

        var ex = Rejected(Envelope(new JsonArray(RawAdventurerEntry(1, blob))));

        Assert.Contains("newer version of the app (save data version 7", ex.Message);
    }

    [Fact]
    public void NothingIsReturnedForAFileThatHasOneBadRecordAmongGoodOnes()
    {
        var file = Envelope(
            new JsonArray(AdventurerEntry(1, Hero("Good one")), AdventurerEntry(2, Hero("Good two"))),
            new JsonArray(AdventureEntry(1, Game("Good")), RawAdventureEntry(2, "###")));

        var ex = Rejected(file);

        Assert.Equal("Adventure 2 ('Raw') has save data that is not valid Base64." + NothingImported, ex.Message);
    }

    #endregion

    #region == No game rules =====

    [Fact]
    public void GameRulesAreNotChecked_NoWeaponNoScrollsZeroRationsAndAnUnusualLevel()
    {
        var player = Hero("Odd");
        player.Weapon = null;
        player.MagicScrolls = new();
        player.Rations = 0;
        player.Level = 99;
        player.HealthPoints = 0;
        player.MaxHealthPoints = 0;
        var file = Envelope(new JsonArray(AdventurerEntry(1, player)), new JsonArray(AdventureEntry(1, Game("Odd game", player))));

        var bundle = SaveBundleReader.Read(Bytes(file));

        var adventurer = bundle.Adventurers[0].Character;
        Assert.Null(adventurer.Weapon);
        Assert.Equal(0, adventurer.Rations); // not refilled: this is the embedded rule, the row rule applies on load
        Assert.Equal(99, adventurer.Level);
        Assert.Equal(0, bundle.Adventures[0].Game.Adventurer.Rations);
    }

    [Fact]
    public void AnAdventurerBlobWithNullContainersAndNullEntries_IsRepairedLikeALoad_NotRejected()
    {
        var blob = BlobWith(Hero("Nulls"), node =>
        {
            node["ArmourPieces"] = new JsonArray(JsonValue.Create<string?>(null), new JsonObject { ["Id"] = 3, ["Name"] = "Cap" });
            node["MagicScrolls"] = null;
            node["Coins"] = null;
            node["NarrativeMoments"] = null;
            node["LargeAndHeavyItems"] = null;
            return node;
        });

        var character = SaveBundleReader.Read(Bytes(Envelope(new JsonArray(RawAdventurerEntry(1, blob))))).Adventurers[0].Character;

        Assert.Single(character.ArmourPieces!);
        Assert.Empty(character.MagicScrolls!);
        Assert.NotNull(character.Coins);
        Assert.NotNull(character.NarrativeMoments);
        Assert.NotNull(character.LargeAndHeavyItems);
    }

    [Fact]
    public void TheAdventurerInsideAnAdventure_IsRepairedLikeALoad_NullEntriesDroppedAndContainersCreated()
    {
        var game = Game("Quest");
        var blob = BlobWith(game, node =>
        {
            var hero = node["Adventurer"]!.AsObject();
            hero["ArmourPieces"] = new JsonArray(JsonValue.Create<string?>(null), new JsonObject { ["Id"] = 3, ["Name"] = "Cap" });
            hero["MagicPotions"] = new JsonArray(JsonValue.Create<string?>(null));
            hero["Coins"] = null;
            hero["NarrativeMoments"] = null;
            return node;
        });

        var embedded = SaveBundleReader.Read(Bytes(Envelope(adventures: new JsonArray(RawAdventureEntry(0, blob))))).Adventures[0].Game.Adventurer;

        Assert.Single(embedded.ArmourPieces!);
        Assert.Empty(embedded.MagicPotions!);
        Assert.NotNull(embedded.Coins);
        Assert.NotNull(embedded.NarrativeMoments);
    }

    [Fact]
    public void ANullName_InsideTheBlobs_BecomesEmpty()
    {
        var blob = BlobWith(Hero(), node => { node["Name"] = null; return node; });
        var bundle = SaveBundleReader.Read(Bytes(Envelope(new JsonArray(RawAdventurerEntry(1, blob)))));

        Assert.Equal(string.Empty, bundle.Adventurers[0].Character.Name);
    }

    #endregion

    #region == Linking =====

    [Fact]
    public void ALinkedAdventure_GetsAWeaponAndRunesBackFromItsAdventurer_ByRefNeverByName()
    {
        var owner = Hero("Owner");
        owner.Weapon = new Weapon { Id = 2, Name = "Dagger" };
        owner.AppliedRunes = 3;
        var lost = Hero("Owner"); // the same name, as a trap
        lost.Weapon = null;
        lost.AppliedRunes = 0;
        var other = Hero("Other");
        other.Weapon = new Weapon { Id = 9, Name = "Axe" };
        other.AppliedRunes = 5;

        var file = Envelope(
            new JsonArray(AdventurerEntry(1, other), AdventurerEntry(2, owner)),
            new JsonArray(AdventureEntry(2, Game("Lost", lost))));

        var embedded = SaveBundleReader.Read(Bytes(file)).Adventures[0].Game.Adventurer;

        Assert.Equal("Dagger", embedded.Weapon!.Name);
        Assert.Equal(3, embedded.AppliedRunes);
    }

    [Fact]
    public void AnUnlinkedAdventure_KeepsANullWeapon_AndItsNewAdventurerHoldsACopy()
    {
        var lost = Hero("Lost");
        lost.Weapon = null;
        lost.AppliedRunes = 0;

        var bundle = SaveBundleReader.Read(Bytes(WithAdventure(Game("Lost", lost))));

        Assert.Null(bundle.Adventures[0].Game.Adventurer.Weapon);
        Assert.Null(bundle.Adventurers[0].Character.Weapon);
        Assert.NotSame(bundle.Adventures[0].Game.Adventurer, bundle.Adventurers[0].Character);
    }

    [Fact]
    public void TheLostWeaponFixture_ThatTheWebAppWrote_IsAcceptedAndRepairedWhenLinked()
    {
        var adventurerBlob = SaveSamples.Fixture("adventurer-v1.txt");
        var lostBlob = SaveSamples.Fixture("adventure-v1-lost-weapon.txt");
        var file = Envelope(
            new JsonArray(RawAdventurerEntry(5, adventurerBlob)),
            new JsonArray(RawAdventureEntry(5, lostBlob)));

        var embedded = SaveBundleReader.Read(Bytes(file)).Adventures[0].Game.Adventurer;

        Assert.Equal("Dagger", embedded.Weapon!.Name);
        Assert.Equal(1, embedded.AppliedRunes);
        Assert.Equal(0, embedded.Rations);
    }

    #endregion

    private sealed class ForwardOnlyStream(byte[] data) : Stream
    {
        private int position;

        public long BytesRead => position;

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => position; set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override int Read(byte[] buffer, int offset, int count)
        {
            var n = Math.Min(count, data.Length - position);
            Array.Copy(data, position, buffer, offset, n);
            position += n;
            return n;
        }

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            var n = Math.Min(buffer.Length, data.Length - position);
            data.AsMemory(position, n).CopyTo(buffer);
            position += n;
            return ValueTask.FromResult(n);
        }
    }
}
