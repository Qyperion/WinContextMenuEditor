using System.Text;
using System.Text.RegularExpressions;

namespace WinContextMenuEditor.Application.Commands;

/// <summary>What has to be said of a line for cmd before it is saved.</summary>
[Flags]
internal enum PromptDoubts
{
    None = 0,

    /// <summary>A path or a name gets quotation marks, and what takes it there takes them for a part of it.</summary>
    MarksTakenAlong = 1,

    /// <summary>One more cmd reads a part of the line. It fills in the <c>%CMDCMDLINE%</c> of a name with a line of its own, and may take away marks.</summary>
    SecondPrompt = 2,

    /// <summary>What cmd makes of the line cannot be told.</summary>
    NotUnderstood = 4,

    /// <summary>A folder that cmd fills in stands outside of marks.</summary>
    FolderNotMarked = 8,

    /// <summary>The path of what was clicked stands where cmd has room for one. A second one would be a command.</summary>
    OnlyForOne = 16,
}

/// <summary>Puts quotation marks around the paths and names in a line for cmd, and tells who gets them. It knows no more of what cmd understands than that takes; the
/// rest is a doubt.</summary>
internal sealed partial class PromptLine
{
    /// <summary>What directly follows a path belongs between its marks, up to one of these.</summary>
    private const string EndsOfPath = " \t\"&|<>()^,;=+'`";

    /// <summary>What may stand before a command and means nothing.</summary>
    private const string BeforeCommand = " \t,;=@";

    /// <summary>In the place of a name among letters.</summary>
    private const char Name = '\uFFFF';

    private static readonly HashSet<string> TakingMarks = new(StringComparer.OrdinalIgnoreCase) { "echo", "path", "prompt", "set", "title" };

    /// <summary>The other commands that are no programs, and take a path.</summary>
    private static readonly HashSet<string> OwnCommands = new(StringComparer.OrdinalIgnoreCase)
    {
        "cd", "chdir", "copy", "del", "dir", "erase", "md", "mkdir", "mklink", "move", "pushd", "rd", "rem", "ren", "rename", "rmdir", "type", "vol",
    };

    private readonly List<Unit> _units = [];
    private readonly StringBuilder _text = new();
    private readonly List<bool> _areReadByPrompt = [];
    private readonly HashSet<string> _started = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _given = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _givenByLoop = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<string> _listed = [];

    private int _index;
    private int _end;
    private int _depth;
    private bool _isQuoted;
    private bool _isReadOtherwise;
    private bool _hasLoop;
    private bool _hasMarksInLoop;
    private bool _hasPipe;
    private bool _keepsName;
    private bool _isFilledInBare;
    private bool _namesOnlyFolder;
    private bool _isForAnother;
    private PromptDoubts _doubts;

    private PromptLine(string line)
    {
        foreach (var token in CommandTokens.Of(line))
        {
            if (token.Kind is CommandTokenKind.Text)
                _units.AddRange(token.Text.Select(letter => new Unit($"{letter}", IsName: false, IsClicked: false, IsFilledInLater: letter is '!')));
            else
                _units.Add(new Unit(token.Text, token.NeedsQuotes, token.IsClickedPath, IsFilledInLater: !token.IsKnownVariable && token.Kind is not (CommandTokenKind.Placeholder or CommandTokenKind.Name)));
        }

        _end = _units.Count;
    }

    private char Letter => LetterAt(_index);

    private bool IsAtEndOfCommand => _index >= _end || Letter is '&' or '|' || (Letter is ')' && _depth > 0);

    /// <param name="program">cmd itself or a batch file.</param>
    /// <param name="arguments">As the user wrote them.</param>
    public static Reading Read(string program, string arguments)
    {
        var isItself = CommandPrompt.IsItself(program);
        var (switches, line) = isItself ? CommandPrompt.Parted(CommandPrompt.AsPromptReads(arguments)) : ("", arguments);
        var reader = new PromptLine(line);
        if (switches.Length == 0)
            reader.ReadArguments(isOfPrompt: false, takesMarks: !isItself);
        reader.ReadCommands();
        var text = $"{reader._text}";
        var folders = Folder().Matches(text);
        // A loop has names from the disk, and so has "forfiles".
        var hasNames = CommandPrompt.HasNames(arguments);
        if (!hasNames && !reader._hasLoop && folders.Count == 0 && !line.Contains("forfiles", StringComparison.OrdinalIgnoreCase))
            return new Reading(CommandTokens.Of(arguments, isForPrompt: true), PromptDoubts.None, [], [], []);

        // "!CD!" is filled in once the line is read, and does no harm there. Behind a pipe the line is read again.
        var doubts = reader._doubts | (folders.Any(folder => (reader._hasPipe || folder.ValueSpan[0] is '%') && CommandPrompt.IsClosed(text[..folder.Index])) ? PromptDoubts.FolderNotMarked : PromptDoubts.None);
        if (reader._isQuoted || (isItself && switches.Length == 0 && AnyRun().IsMatch(line)) || line.Contains("CMDCMDLINE", StringComparison.OrdinalIgnoreCase))
            doubts |= PromptDoubts.NotUnderstood;
        // Before a pipe a whole loop is given to another one, and as a text. So is what a variable holds.
        if ((reader._hasPipe && (reader._hasLoop || (reader._keepsName && reader._isFilledInBare)))
            || (!reader._namesOnlyFolder && Prompt().IsMatch(CommandTokens.Expand(line.Replace("%%", "%", StringComparison.Ordinal)))))
        {
            doubts |= PromptDoubts.SecondPrompt;
        }

        var names = 0;
        var tokens = CommandTokens.Of(hasNames ? switches + text : arguments, isForPrompt: true)
            .ConvertAll(token => token.NeedsQuotes && names < reader._areReadByPrompt.Count ? token with { IsReadByPrompt = reader._areReadByPrompt[names++] && token.IsPath } : token);
        return new Reading(tokens, doubts, reader._started, reader._given, reader._givenByLoop);
    }

    /// <summary>True for the folder a command starts in, and nothing in it.</summary>
    public static bool IsFolder(string path) => Folder().Match(path).Length is > 0 and var length && length == path.TrimEnd('\\').Length;

    /// <summary>True for a command that is no program.</summary>
    public static bool IsOwn(string name) => TakingMarks.Contains(name) || OwnCommands.Contains(name) || name.ToUpperInvariant() is "CALL" or "DO" or "ELSE" or "FOR" or "IF" or "START";

    private void ReadCommands()
    {
        while (_index < _end)
            ReadNext();
    }

    /// <summary>A command, or what stands before one.</summary>
    private void ReadNext()
    {
        var letter = Letter;
        if (letter is '<' or '>' || (char.IsAsciiDigit(letter) && LetterAt(_index + 1) is '<' or '>'))
        {
            var start = _index;
            ReadRedirection();
            DoubtSeveral(start);
        }
        else if (letter is '&' or '|' or '(' or ')' || BeforeCommand.Contains(letter, StringComparison.Ordinal))
        {
            _hasPipe |= letter is '|' && LetterAt(_index + 1) is not '|' && _text is not [.., '|'];
            _depth = letter is '(' ? _depth + 1 : letter is ')' ? Math.Max(0, _depth - 1) : _depth;
            Take();
        }
        else
        {
            ReadCommand();
        }
    }

    private void ReadCommand()
    {
        var start = _index;
        (_isReadOtherwise, _namesOnlyFolder) = (false, false);
        var name = CommandHere();
        Take(name.Length);
        switch (name.ToUpperInvariant())
        {
            case "CALL" or "DO" or "ELSE":
                break;
            case "IF":
                ReadCondition();
                DoubtSeveral(start);
                break;
            case "FOR":
                ReadLoop();
                break;
            case "START":
                _namesOnlyFolder = ReadStart() && start == 0;
                break;
            case "":
                ReadProgram();
                break;
            default:
                ReadArguments(isOfPrompt: true, takesMarks: TakingMarks.Contains(name));
                _keepsName |= Is(name, "set") && MayHaveName(start);
                break;
        }
    }

    /// <returns>The program, and true when there may be a name in what it gets.</returns>
    private (Word Program, bool GetsName) ReadProgram()
    {
        var program = ReadWord(isOfPrompt: true);
        var (start, doubts, hasLoop) = (_index, _doubts, _hasLoop);
        if (CommandPrompt.IsItself(program.Text) && TakeSwitches())
        {
            // One more cmd reads the rest as this one does. What a loop in there finds is not read again.
            if (!_isForAnother)
            {
                _isForAnother = true;
                while (!IsAtEndOfCommand)
                    ReadNext();
                (_isForAnother, _hasLoop) = (false, hasLoop);
            }

            return (program, MayHaveName(start));
        }

        _doubts = PromptDoubts.None;
        ReadArguments(isOfPrompt: false, takesMarks: true);
        if (_doubts.HasFlag(PromptDoubts.MarksTakenAlong))
            _given.Add(program.Text);
        var getsName = MayHaveName(start);
        if (_hasLoop && getsName)
            _givenByLoop.Add(program.Text);
        _doubts = doubts | (_doubts & ~PromptDoubts.MarksTakenAlong);
        return (program, getsName);
    }

    /// <summary>Takes the switches of another cmd.</summary>
    /// <returns>False when it is to run nothing.</returns>
    private bool TakeSwitches()
    {
        var switches = CommandPrompt.Parted(string.Concat(_units[_index.._end].Select(unit => unit.Text))).Switches.Length;
        Take(switches);
        return switches > 0;
    }

    /// <param name="isOfPrompt">True when cmd takes them itself. To a program a backslash before a mark has to be doubled, and cmd finds no folder by such a path.</param>
    private void ReadArguments(bool isOfPrompt, bool takesMarks)
    {
        for (SkipSpaces(); !IsAtEndOfCommand; SkipSpaces())
        {
            if (Letter is '<' or '>')
                ReadRedirection();
            else
                ReadValue(isOfPrompt, takesMarks);
        }
    }

    private void ReadRedirection()
    {
        while (char.IsAsciiDigit(Letter) || Letter is '<' or '>')
            Take();
        if (Letter is '&')
        {
            Take(2);
            return;
        }

        SkipSpaces();
        ReadWord(isOfPrompt: true);
    }

    private void ReadCondition()
    {
        SkipSpaces();
        while (Letter is '/' || Is(NextWord(), "not"))
            TakeWord();

        if (Is(NextWord(), "exist"))
        {
            TakeWord();
            // "nul" is in every folder, but not between marks.
            if (ReadWord(isOfPrompt: true).IsMarked && $"{_text}".EndsWith("\\nul\"", StringComparison.OrdinalIgnoreCase))
                _text.Remove(_text.Length - 4, 3);
        }
        else if (Is(NextWord(), "defined") || Is(NextWord(), "errorlevel") || Is(NextWord(), "cmdextversion"))
        {
            TakeWord();
            ReadValue(isOfPrompt: true, takesMarks: true);
        }
        else
        {
            ReadValue(isOfPrompt: true, takesMarks: true, endsAtEquals: true);
            SkipSpaces();
            if (Letter is '=')
                Take(2);
            else
                TakeWord();
            SkipSpaces();
            ReadValue(isOfPrompt: true, takesMarks: true, endsAtEquals: true);
        }
    }

    private void ReadLoop()
    {
        SkipSpaces();
        var kind = Letter is '/' ? TakeWord() : "";
        _hasLoop |= !Is(kind, "/l"); // that one counts

        // Before the variable stand the options of "/f", or the folder of "/r".
        var (optionsAt, options) = (_text.Length, "");
        while (!IsAtEndOfCommand && Letter is not ('%' or '<' or '>') && !Is(NextWord(), "in"))
        {
            options += ReadWord(isOfPrompt: true).Text;
            SkipSpaces();
        }

        TakeWord();
        if (!Is(NextWord(), "in"))
        {
            _doubts |= PromptDoubts.NotUnderstood;
            return;
        }

        TakeWord();
        if (Letter is not '(')
        {
            _doubts |= PromptDoubts.NotUnderstood;
            return;
        }

        Take();
        SkipSpaces();
        _depth++;
        if (Is(kind, "/f"))
        {
            // What it takes apart may be anything.
            _listed.Add("*");
            ReadListOfTexts(options, optionsAt);
            return;
        }

        var list = ReadList();
        // With "/d" these are folders, and a folder is all that this stands for.
        _listed.AddRange(Is(kind, "/d") ? ["%W"] : list.Select(word => word.Text));
        // What is found by a star has no marks.
        _hasMarksInLoop |= list.Exists(word => word.IsMarked && !word.Text.Contains('*', StringComparison.Ordinal));
    }

    /// <summary>What "for /f" takes apart. Between marks it is a text or a command, and without any the file to read.</summary>
    private void ReadListOfTexts(string options, int optionsAt)
    {
        var isForMarks = options.Contains("usebackq", StringComparison.OrdinalIgnoreCase);
        var letter = Letter;
        if (letter == (isForMarks ? '`' : '\''))
        {
            ReadCommandOfList(letter);
            return;
        }

        if (!ReadList().Exists(word => word.IsMarked))
            return;

        // The marks are ours, and with this option a file may stand between some.
        if (isForMarks)
            _doubts |= letter is '\'' ? PromptDoubts.MarksTakenAlong : PromptDoubts.None;
        else if (letter is '"' || (options.Length > 0 && _text[optionsAt] is not '"'))
            _doubts |= PromptDoubts.NotUnderstood;
        else
            _text.Insert(options.Length > 0 ? optionsAt + 1 : optionsAt, options.Length > 0 ? "usebackq " : "\"usebackq\" ");
    }

    private void ReadCommandOfList(char mark)
    {
        var end = _index + 1;
        while (end < _end && !(LetterAt(end) == mark && _units[(end + 1).._end].SkipWhile(unit => IsSpace(unit.Text[0])).FirstOrDefault().Text is ")"))
            end++;
        if (end == _end)
        {
            _doubts |= PromptDoubts.NotUnderstood;
            return;
        }

        if (_units[_index..end].Exists(unit => unit.MayBeName))
            _doubts |= PromptDoubts.SecondPrompt;
        Take();
        var (depth, limit) = (_depth, _end);
        (_depth, _end) = (0, end);
        ReadCommands();
        (_depth, _end) = (depth, limit);
        Take();
    }

    private List<Word> ReadList()
    {
        List<Word> words = [];
        for (SkipSpaces(); !IsAtEndOfCommand && Letter is not ('<' or '>'); SkipSpaces())
            words.Add(ReadWord(isOfPrompt: false));
        return words;
    }

    /// <returns>True when a name is nowhere but in the folder it starts in. With what cmd fills in for a part of it there is no such folder, and nothing starts.</returns>
    private bool ReadStart()
    {
        var start = _index;
        var (hasTitle, hasNameInTitle) = (false, false);
        for (SkipSpaces(); Letter is '/' || (Letter is '"' && !hasTitle); SkipSpaces())
        {
            if (Letter is '"')
            {
                (hasTitle, hasNameInTitle) = (true, ReadWord(isOfPrompt: true).MayBeName);
                continue;
            }

            var option = ReadWord(isOfPrompt: true).Text;
            if (new[] { "/d", "/affinity", "/node", "/machine" }.Any(ofValue => option.EndsWith(ofValue, StringComparison.OrdinalIgnoreCase)))
            {
                SkipSpaces();
                ReadWord(isOfPrompt: true);
            }
        }

        DoubtSeveral(start);
        if (IsAtEndOfCommand || Letter is '<' or '>')
        {
            // With a title alone it starts cmd, and that gets the title.
            if (hasNameInTitle)
                _doubts |= PromptDoubts.SecondPrompt;
            ReadArguments(isOfPrompt: true, takesMarks: false);
            return false;
        }

        var programStart = _text.Length;
        var (program, getsName) = ReadProgram();
        // What comes first between marks is the title of a window, and nothing is opened then.
        if (!hasTitle && _text[programStart] is '"')
            _text.Insert(programStart, "\"\" ");
        // The variable of a loop stands for what the loop goes through.
        if (program.MayBeName || getsName)
            _started.UnionWith(program.MayBeName && _listed.Count > 0 && program.Text.TrimStart('%', '~').Length == 1 ? _listed : [program.Text]);
        return hasTitle && !hasNameInTitle && !program.MayBeName && !getsName;
    }

    /// <summary>Behind the paths comes a command, so there must not be more than one.</summary>
    private void DoubtSeveral(int start) => _doubts |= _units[start.._index].Exists(unit => unit.IsClicked) ? PromptDoubts.OnlyForOne : PromptDoubts.None;

    private void ReadValue(bool isOfPrompt, bool takesMarks, bool endsAtEquals = false)
    {
        var start = _index;
        var word = ReadWord(isOfPrompt, endsAtEquals);
        // "%%~x" is without them.
        if (takesMarks && (word.IsMarked || (_hasMarksInLoop && Enumerable.Range(start, _index - start).Any(index => _units[index].IsFilledInLater && LetterAt(index + 1) is not '~'))))
            _doubts |= PromptDoubts.MarksTakenAlong;
    }

    private Word ReadWord(bool isOfPrompt, bool endsAtEquals = false)
    {
        var (start, textStart) = (_index, _text.Length);
        var isMarked = false;
        while (_index < _end && (_isQuoted || !(IsSpace(Letter) || IsAtEndOfCommand || Letter is '<' or '>' || (Letter is '=' && endsAtEquals))))
        {
            if (Letter is '"')
            {
                // A program takes such a mark for a part of what it gets, so from here on what is outside of marks to one of the two is inside to the other.
                _isReadOtherwise ^= Backslashes() % 2 == 1;
                _isQuoted = !_isQuoted;
                Take();
            }
            else if (Letter is '^' && !_isQuoted)
            {
                // The sign behind it is a plain one, and a path begins with one in any case.
                if (LetterAt(_index + 1) is Name)
                {
                    _index++;
                    continue;
                }

                if (LetterAt(_index + 1) is '"' or '\0')
                    _doubts |= PromptDoubts.NotUnderstood;
                Take(2);
            }
            else if (Letter is Name && !_isQuoted)
            {
                isMarked = true;
                if (_isReadOtherwise && !isOfPrompt)
                    _doubts |= PromptDoubts.NotUnderstood;
                ReadPath(isOfPrompt, textStart);
            }
            else
            {
                _isFilledInBare |= !_isQuoted && _units[_index].IsFilledInLater;
                Take(isOfPrompt: isOfPrompt);
            }
        }

        return new Word(string.Concat(_units[start.._index].Where(unit => unit.Text is not "\"").Select(unit => unit.Text)), isMarked, MayHaveName(start));
    }

    /// <param name="wordStart">Where the word it is in begins in the text.</param>
    private void ReadPath(bool isOfPrompt, int wordStart)
    {
        // A backslash directly before a mark makes that a letter to a program, so a folder before a name goes between the marks as well.
        var start = _text.Length;
        if (_text is [.., '\\'])
        {
            while (start > wordStart && !EndsOfPath.Contains(_text[start - 1], StringComparison.Ordinal))
                start--;
        }

        // Two marks side by side are one that belongs to the text, so a pair that stands directly before or behind goes on instead.
        if (start > 0 && _text[start - 1] is '"' && (start == 1 || _text[start - 2] is not '^'))
            _text.Remove(start - 1, 1);
        else
            _text.Insert(start, '"');
        while (_index < _end && !EndsOfPath.Contains(Letter, StringComparison.Ordinal))
            Take(isOfPrompt: isOfPrompt);

        if (Letter is '"')
        {
            _index++;
            _isQuoted = true;
            return;
        }

        _text.Insert(_text.Length - (isOfPrompt ? 0 : Backslashes()), '"');
    }

    private int Backslashes()
    {
        var count = 0;
        while (count < _text.Length && _text[_text.Length - count - 1] is '\\')
            count++;
        return count;
    }

    /// <summary>The name of a command that is no program, or nothing.</summary>
    private string CommandHere()
    {
        var count = 0;
        while (char.IsAsciiLetter(LetterAt(_index + count)))
            count++;
        var name = string.Concat(_units.Skip(_index).Take(count).Select(unit => unit.Text));
        var behind = string.Concat(Enumerable.Range(_index + count, 4).Select(LetterAt));

        // "dir/b", "cd.." and "echo.text" are such commands as well, and "type.exe" is not.
        return !IsOwn(name) || char.IsAsciiDigit(behind[0]) || behind[0] is '_' or '-' or Name
            || (behind[0] is '.' && (Is(name, "echo") ? CommandLine.IsStartable(behind) : char.IsAsciiLetterOrDigit(behind[1]))) ? "" : name;
    }

    private bool MayHaveName(int start) => _units[start.._index].Exists(unit => unit.MayBeName);

    private char LetterAt(int index) => index >= _end ? '\0' : _units[index].IsName ? Name : _units[index].Text[0];

    /// <summary>What comes up to a space or a sign, without taking it.</summary>
    private string NextWord() => string.Concat(_units[_index.._end].TakeWhile(unit => !unit.IsName && !EndsOfPath.Contains(unit.Text[0], StringComparison.Ordinal)).Select(unit => unit.Text));

    /// <summary>Takes it, and the spaces behind it.</summary>
    private string TakeWord()
    {
        var word = NextWord();
        for (var end = _text.Length + word.Length; _text.Length < end;)
            Take();
        SkipSpaces();
        return word;
    }

    private void SkipSpaces()
    {
        while (IsSpace(Letter))
            Take();
    }

    private void Take(int count = 1, bool isOfPrompt = false)
    {
        for (; count > 0 && _index < _end; count--)
        {
            var unit = _units[_index++];
            _text.Append(unit.Text);
            if (unit.IsName)
                _areReadByPrompt.Add(isOfPrompt);
        }
    }

    private static bool IsSpace(char letter) => letter is ' ' or '\t';

    private static bool Is(string text, string other) => string.Equals(text, other, StringComparison.OrdinalIgnoreCase);

    [GeneratedRegex("/[ckr]", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex AnyRun();

    /// <summary>Another cmd that is given a line, whoever starts it. At the end of this one <c>%CMDCMDLINE%</c> in a name puts the rest of the name behind it.</summary>
    [GeneratedRegex("""(?<![\w./-])cmd(\.exe)?((["\s]*/\w(:\w+)?)*?["\s]*/[ckr]|["\s)]*$)|(?<!\|)\|\s*cmd(\.exe)?(?![\w.\\:-])""", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Prompt();

    /// <summary>The folder a command starts in: the one that was clicked, or that of what was clicked.</summary>
    [GeneratedRegex("(%{1,2}|!)(CD|__CD__)(:[^%]*)?(%{1,2}|!)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Folder();

    /// <param name="Tokens">With a pair of marks around every path and name.</param>
    /// <param name="Started">What "start" is to open together with a name: of a batch file another cmd gets it.</param>
    /// <param name="Given">The programs that get a path or a name whose marks were put there. When that is a batch file, they are in what it reads.</param>
    /// <param name="GivenByLoop">Those that get a name in a loop. A batch file reads it as a part of its lines, and what the loop puts into it may have marks.</param>
    internal sealed record Reading(
        List<CommandToken> Tokens, PromptDoubts Doubts, IReadOnlyCollection<string> Started, IReadOnlyCollection<string> Given, IReadOnlyCollection<string> GivenByLoop);

    /// <param name="Text">A letter, or what stands for something else.</param>
    /// <param name="IsClicked">True for the path of what was clicked, of which several files have one each.</param>
    /// <param name="IsFilledInLater">True for the start of a variable that cmd fills in, which may hold a name.</param>
    private readonly record struct Unit(string Text, bool IsName, bool IsClicked, bool IsFilledInLater)
    {
        public bool MayBeName => IsName || IsFilledInLater;
    }

    /// <param name="Text">Without quotation marks.</param>
    /// <param name="IsMarked">True when it got some here.</param>
    private sealed record Word(string Text, bool IsMarked, bool MayBeName);
}
