using System.Collections.Concurrent;
using System.Globalization;
using System.Text;

namespace YGOProSharp.EgoOcg.Scripting;

/// <summary>
/// 纯 C# Lua 5.3 / 5.4 → Lua 5.2 兼容词法与表达式转译器（零原生依赖，保留原始行号与注释）：
/// 1) 自动修复 <c>Lua-CSharp</c> 词法器对数字字面量紧贴注释（如 <c>0x10000--comment</c>）报 <c>malformed number</c> 的问题；
/// 2) 按 Lua 5.4 完整运算符优先级将位运算（<c>|</c>、<c>~</c> 二元异或、<c>&amp;</c>、<c>&lt;&lt;</c>、<c>&gt;&gt;</c>、一元 <c>~</c>）与整除（<c>//</c>）
///    无损转译为宿主 64 位整数原语调用（<c>__ego_bor</c> / <c>__ego_bxor</c> / <c>__ego_band</c> / <c>__ego_shl</c> / <c>__ego_shr</c> / <c>__ego_bnot</c> / <c>__ego_idiv</c>）；
/// 3) 兼容剥离 Lua 5.4 局部变量属性（<c>&lt;const&gt;</c> / <c>&lt;close&gt;</c>）与字符串 <c>\u{XXXX}</c> 转义。
/// </summary>
public static class EgoLua54CompatTranspiler
{
    private static readonly ConcurrentDictionary<string, string> TranspileCache = new(StringComparer.Ordinal);

    public static string TranspileToLua52(string source)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (source.Length == 0)
            return source;

        // 快速缓存命中（同一脚本在多局复用时 O(1) 零重新解析）
        if (source.Length <= 262_144 && TranspileCache.TryGetValue(source, out string? cached))
            return cached;

        List<Token> tokens = Lex(source, out bool needsRewrite, out bool hadLexFix);
        string result;
        if (!needsRewrite)
        {
            if (!hadLexFix)
            {
                result = source;
            }
            else
            {
                StringBuilder sb = new(source.Length + 64);
                for (int i = 0; i < tokens.Count; i++)
                {
                    sb.Append(tokens[i].LeadingTrivia);
                    sb.Append(tokens[i].Text);
                }
                result = sb.ToString();
            }
        }
        else
        {
            Parser parser = new(tokens);
            result = parser.RewriteChunk();
        }

        if (source.Length <= 262_144 && TranspileCache.Count < 4096)
            TranspileCache.TryAdd(source, result);

        return result;
    }

    private enum TokenKind
    {
        Eof,
        Identifier,
        Number,
        String,
        Keyword,
        Symbol,
        // Lua 5.3 / 5.4 特有或关键运算符
        Pipe,       // |
        Tilde,      // ~ (二元异或或一元取反)
        Amp,        // &
        Shl,        // <<
        Shr,        // >>
        FloorDiv,   // //
        NotEq,      // ~=
        EqEq,       // ==
        Le,         // <=
        Ge,         // >=
        Lt,         // <
        Gt,         // >
        Concat,     // ..
        Dots,       // ...
        ColonColon, // ::
        Plus,
        Minus,
        Star,
        Slash,
        Percent,
        Caret,
        Hash,
        LParen,
        RParen,
        LBracket,
        RBracket,
        LBrace,
        RBrace,
        Comma,
        Semicolon,
        Assign,
        Dot,
        Colon
    }

    private readonly record struct Token(TokenKind Kind, string Text, string LeadingTrivia);

    private static readonly HashSet<string> Keywords = new(StringComparer.Ordinal)
    {
        "and", "break", "do", "else", "elseif", "end", "false", "for",
        "function", "goto", "if", "in", "local", "nil", "not", "or",
        "repeat", "return", "then", "true", "until", "while"
    };

    private static List<Token> Lex(string src, out bool needsRewrite, out bool hadLexFix)
    {
        List<Token> tokens = new(Math.Max(16, src.Length / 4));
        needsRewrite = false;
        hadLexFix = false;

        int i = 0;
        int n = src.Length;
        StringBuilder trivia = new();

        while (true)
        {
            trivia.Clear();
            // 收集空白与注释 trivia
            while (i < n)
            {
                char c = src[i];
                if (c is ' ' or '\t' or '\r' or '\n' or '\f' or '\v')
                {
                    trivia.Append(c);
                    i++;
                    continue;
                }

                if (c == '-' && i + 1 < n && src[i + 1] == '-')
                {
                    // 修复 Lua-CSharp 词法器缺陷：若前一个 token 是数字且之间无空白（如 0x10000--注释），补一个空格
                    if (trivia.Length == 0 && tokens.Count > 0 && tokens[^1].Kind == TokenKind.Number)
                    {
                        trivia.Append(' ');
                        hadLexFix = true;
                    }

                    int commentStart = i;
                    i += 2;
                    if (i < n && src[i] == '[' && TryMatchLongBracketOpen(src, i, out int eqCount, out int afterOpen))
                    {
                        i = afterOpen;
                        SkipLongBracketBody(src, ref i, eqCount);
                    }
                    else
                    {
                        while (i < n && src[i] != '\n')
                            i++;
                    }
                    trivia.Append(src, commentStart, i - commentStart);
                    continue;
                }

                break;
            }

            string lead = trivia.ToString();
            if (i >= n)
            {
                tokens.Add(new Token(TokenKind.Eof, string.Empty, lead));
                break;
            }

            char ch = src[i];

            // 修复 Lua-CSharp 词法器缺陷：数字（尤其是十六进制字面量 0x...）紧跟运算符或分隔符（如 0xd7e0000+... / [0x1002]=true）会误报 malformed number
            if (lead.Length == 0 && tokens.Count > 0 && tokens[^1].Kind == TokenKind.Number)
            {
                bool prevIsHex = tokens[^1].Text.StartsWith("0x", StringComparison.OrdinalIgnoreCase);
                if (ch is '+' or '-' or '*' or '/' or '%' or '^' or '=' or '<' or '>' or '~' or '&' or '|' ||
                    (prevIsHex && ch is ']' or '}' or ')' or ':' or ',' or ';'))
                {
                    lead = " ";
                    hadLexFix = true;
                }
            }

            // 标识符或关键字
            if (IsIdentStart(ch))
            {
                int start = i++;
                while (i < n && IsIdentPart(src[i]))
                    i++;
                string ident = src[start..i];
                TokenKind kind = Keywords.Contains(ident) ? TokenKind.Keyword : TokenKind.Identifier;
                tokens.Add(new Token(kind, ident, lead));
                continue;
            }

            // 数字字面量（十进制 / 十六进制 / 科学计数法）
            if (char.IsAsciiDigit(ch) || (ch == '.' && i + 1 < n && char.IsAsciiDigit(src[i + 1])))
            {
                int start = i;
                bool isHex = ch == '0' && i + 1 < n && src[i + 1] is 'x' or 'X';
                if (isHex)
                {
                    i += 2;
                    while (i < n && (char.IsAsciiHexDigit(src[i]) || src[i] == '.'))
                        i++;
                    if (i < n && src[i] is 'p' or 'P')
                    {
                        i++;
                        if (i < n && src[i] is '+' or '-')
                            i++;
                        while (i < n && char.IsAsciiDigit(src[i]))
                            i++;
                    }
                }
                else
                {
                    while (i < n && char.IsAsciiDigit(src[i]))
                        i++;
                    if (i < n && src[i] == '.' && !(i + 1 < n && src[i + 1] == '.'))
                    {
                        i++;
                        while (i < n && char.IsAsciiDigit(src[i]))
                            i++;
                    }
                    if (i < n && src[i] is 'e' or 'E')
                    {
                        i++;
                        if (i < n && src[i] is '+' or '-')
                            i++;
                        while (i < n && char.IsAsciiDigit(src[i]))
                            i++;
                    }
                }
                tokens.Add(new Token(TokenKind.Number, src[start..i], lead));
                continue;
            }

            // 引号字符串
            if (ch is '\'' or '"')
            {
                string rawStr = ReadQuotedString(src, ref i, ref hadLexFix);
                tokens.Add(new Token(TokenKind.String, rawStr, lead));
                continue;
            }

            // 长括号字符串 [=[...]=]
            if (ch == '[' && TryMatchLongBracketOpen(src, i, out int strEq, out int strAfterOpen))
            {
                int start = i;
                i = strAfterOpen;
                SkipLongBracketBody(src, ref i, strEq);
                tokens.Add(new Token(TokenKind.String, src[start..i], lead));
                continue;
            }

            // 多字符与单字符符号
            char next = i + 1 < n ? src[i + 1] : '\0';
            if (ch == '~' && next == '=')
            {
                tokens.Add(new Token(TokenKind.NotEq, "~=", lead));
                i += 2;
                continue;
            }
            if (ch == '=' && next == '=')
            {
                tokens.Add(new Token(TokenKind.EqEq, "==", lead));
                i += 2;
                continue;
            }
            if (ch == '<' && next == '=')
            {
                tokens.Add(new Token(TokenKind.Le, "<=", lead));
                i += 2;
                continue;
            }
            if (ch == '>' && next == '=')
            {
                tokens.Add(new Token(TokenKind.Ge, ">=", lead));
                i += 2;
                continue;
            }
            if (ch == '<' && next == '<')
            {
                tokens.Add(new Token(TokenKind.Shl, "<<", lead));
                needsRewrite = true;
                i += 2;
                continue;
            }
            if (ch == '>' && next == '>')
            {
                tokens.Add(new Token(TokenKind.Shr, ">>", lead));
                needsRewrite = true;
                i += 2;
                continue;
            }
            if (ch == '/' && next == '/')
            {
                tokens.Add(new Token(TokenKind.FloorDiv, "//", lead));
                needsRewrite = true;
                i += 2;
                continue;
            }
            if (ch == ':' && next == ':')
            {
                tokens.Add(new Token(TokenKind.ColonColon, "::", lead));
                i += 2;
                continue;
            }
            if (ch == '.' && next == '.')
            {
                if (i + 2 < n && src[i + 2] == '.')
                {
                    tokens.Add(new Token(TokenKind.Dots, "...", lead));
                    i += 3;
                }
                else
                {
                    tokens.Add(new Token(TokenKind.Concat, "..", lead));
                    i += 2;
                }
                continue;
            }

            i++;
            TokenKind singleKind = ch switch
            {
                '|' => TokenKind.Pipe,
                '~' => TokenKind.Tilde,
                '&' => TokenKind.Amp,
                '<' => TokenKind.Lt,
                '>' => TokenKind.Gt,
                '+' => TokenKind.Plus,
                '-' => TokenKind.Minus,
                '*' => TokenKind.Star,
                '/' => TokenKind.Slash,
                '%' => TokenKind.Percent,
                '^' => TokenKind.Caret,
                '#' => TokenKind.Hash,
                '(' => TokenKind.LParen,
                ')' => TokenKind.RParen,
                '[' => TokenKind.LBracket,
                ']' => TokenKind.RBracket,
                '{' => TokenKind.LBrace,
                '}' => TokenKind.RBrace,
                ',' => TokenKind.Comma,
                ';' => TokenKind.Semicolon,
                '=' => TokenKind.Assign,
                '.' => TokenKind.Dot,
                ':' => TokenKind.Colon,
                _ => TokenKind.Symbol
            };

            if (singleKind is TokenKind.Pipe or TokenKind.Tilde or TokenKind.Amp)
                needsRewrite = true;

            // Lua 5.4 局部变量属性 `local x <const> = ...` 也触发重写以剥离属性标注
            if (singleKind == TokenKind.Lt && tokens.Count > 0 && tokens[^1].Kind == TokenKind.Identifier &&
                i < n && (src.AsSpan(i).StartsWith("const>", StringComparison.Ordinal) || src.AsSpan(i).StartsWith("close>", StringComparison.Ordinal)))
            {
                needsRewrite = true;
            }

            tokens.Add(new Token(singleKind, ch.ToString(), lead));
        }

        return tokens;
    }

    private static string ReadQuotedString(string src, ref int i, ref bool hadLexFix)
    {
        int start = i;
        char quote = src[i++];
        int n = src.Length;
        StringBuilder? rewritten = null;

        while (i < n)
        {
            char c = src[i++];
            if (c == '\\' && i < n)
            {
                char esc = src[i];
                // 转换 Lua 5.3+ \u{XXXX} 为 UTF-8 字节转义序列
                if (esc == 'u' && i + 1 < n && src[i + 1] == '{')
                {
                    int close = src.IndexOf('}', i + 2);
                    if (close > i + 2 && int.TryParse(src.AsSpan(i + 2, close - (i + 2)), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int cp))
                    {
                        rewritten ??= new StringBuilder(src[start..(i - 1)]);
                        string utf = char.ConvertFromUtf32(cp);
                        foreach (byte b in Encoding.UTF8.GetBytes(utf))
                            rewritten.Append('\\').Append(b);
                        i = close + 1;
                        hadLexFix = true;
                        continue;
                    }
                }

                rewritten?.Append('\\').Append(esc);
                i++;
                continue;
            }

            rewritten?.Append(c);
            if (c == quote)
                break;
        }

        return rewritten is not null ? rewritten.ToString() : src[start..i];
    }

    private static bool TryMatchLongBracketOpen(string src, int index, out int eqCount, out int afterOpen)
    {
        eqCount = 0;
        afterOpen = index;
        if (index >= src.Length || src[index] != '[')
            return false;

        int j = index + 1;
        while (j < src.Length && src[j] == '=')
        {
            eqCount++;
            j++;
        }

        if (j < src.Length && src[j] == '[')
        {
            afterOpen = j + 1;
            return true;
        }
        return false;
    }

    private static void SkipLongBracketBody(string src, ref int i, int eqCount)
    {
        int n = src.Length;
        while (i < n)
        {
            if (src[i] == ']')
            {
                int j = i + 1;
                int matched = 0;
                while (j < n && matched < eqCount && src[j] == '=')
                {
                    matched++;
                    j++;
                }
                if (matched == eqCount && j < n && src[j] == ']')
                {
                    i = j + 1;
                    return;
                }
            }
            i++;
        }
    }

    private static bool IsIdentStart(char c) => char.IsAsciiLetter(c) || c == '_';
    private static bool IsIdentPart(char c) => char.IsAsciiLetterOrDigit(c) || c == '_';

    /// <summary>
    /// 递归下降 Lua 5.4 语句与表达式重写器：仅改写 Lua 5.3/5.4 运算符节点，其余源码与行号 trivia 原样输出。
    /// </summary>
    private sealed class Parser(List<Token> tokens)
    {
        private int _pos;

        private Token Current => _pos < tokens.Count ? tokens[_pos] : tokens[^1];
        private Token Peek(int offset) => _pos + offset < tokens.Count ? tokens[_pos + offset] : tokens[^1];

        private Token Consume()
        {
            Token t = Current;
            if (_pos < tokens.Count - 1)
                _pos++;
            return t;
        }

        private bool IsKeyword(string kw) => Current.Kind == TokenKind.Keyword && Current.Text == kw;

        public string RewriteChunk()
        {
            StringBuilder sb = new(tokens.Count * 6);
            ParseBlock(sb, stopAtBlockEnd: false);
            if (Current.Kind == TokenKind.Eof)
                sb.Append(Current.LeadingTrivia);
            return sb.ToString();
        }

        private void ParseBlock(StringBuilder sb, bool stopAtBlockEnd)
        {
            while (Current.Kind != TokenKind.Eof)
            {
                if (stopAtBlockEnd && IsBlockEndKeyword())
                    break;
                ParseStatement(sb);
            }
        }

        private bool IsBlockEndKeyword() =>
            Current.Kind == TokenKind.Keyword && Current.Text is "else" or "elseif" or "end" or "until";

        private void ParseStatement(StringBuilder sb)
        {
            if (Current.Kind == TokenKind.Semicolon)
            {
                Emit(sb, Consume());
                return;
            }

            if (Current.Kind == TokenKind.ColonColon)
            {
                // ::label::
                Emit(sb, Consume());
                if (Current.Kind == TokenKind.Identifier) Emit(sb, Consume());
                if (Current.Kind == TokenKind.ColonColon) Emit(sb, Consume());
                return;
            }

            if (Current.Kind == TokenKind.Keyword)
            {
                switch (Current.Text)
                {
                    case "break":
                        Emit(sb, Consume());
                        return;
                    case "goto":
                        Emit(sb, Consume());
                        if (Current.Kind == TokenKind.Identifier) Emit(sb, Consume());
                        return;
                    case "do":
                        Emit(sb, Consume());
                        ParseBlock(sb, stopAtBlockEnd: true);
                        if (IsKeyword("end")) Emit(sb, Consume());
                        return;
                    case "while":
                        Emit(sb, Consume());
                        sb.Append(ParseExpr());
                        if (IsKeyword("do")) Emit(sb, Consume());
                        ParseBlock(sb, stopAtBlockEnd: true);
                        if (IsKeyword("end")) Emit(sb, Consume());
                        return;
                    case "repeat":
                        Emit(sb, Consume());
                        ParseBlock(sb, stopAtBlockEnd: true);
                        if (IsKeyword("until"))
                        {
                            Emit(sb, Consume());
                            sb.Append(ParseExpr());
                        }
                        return;
                    case "if":
                        Emit(sb, Consume());
                        sb.Append(ParseExpr());
                        if (IsKeyword("then")) Emit(sb, Consume());
                        ParseBlock(sb, stopAtBlockEnd: true);
                        while (IsKeyword("elseif"))
                        {
                            Emit(sb, Consume());
                            sb.Append(ParseExpr());
                            if (IsKeyword("then")) Emit(sb, Consume());
                            ParseBlock(sb, stopAtBlockEnd: true);
                        }
                        if (IsKeyword("else"))
                        {
                            Emit(sb, Consume());
                            ParseBlock(sb, stopAtBlockEnd: true);
                        }
                        if (IsKeyword("end")) Emit(sb, Consume());
                        return;
                    case "for":
                        Emit(sb, Consume());
                        if (Current.Kind == TokenKind.Identifier) Emit(sb, Consume());
                        if (Current.Kind == TokenKind.Assign)
                        {
                            Emit(sb, Consume());
                            sb.Append(ParseExpr());
                            if (Current.Kind == TokenKind.Comma)
                            {
                                Emit(sb, Consume());
                                sb.Append(ParseExpr());
                            }
                            if (Current.Kind == TokenKind.Comma)
                            {
                                Emit(sb, Consume());
                                sb.Append(ParseExpr());
                            }
                        }
                        else
                        {
                            while (Current.Kind == TokenKind.Comma)
                            {
                                Emit(sb, Consume());
                                if (Current.Kind == TokenKind.Identifier) Emit(sb, Consume());
                            }
                            if (IsKeyword("in"))
                            {
                                Emit(sb, Consume());
                                ParseExprList(sb);
                            }
                        }
                        if (IsKeyword("do")) Emit(sb, Consume());
                        ParseBlock(sb, stopAtBlockEnd: true);
                        if (IsKeyword("end")) Emit(sb, Consume());
                        return;
                    case "function":
                        Emit(sb, Consume());
                        ParseFuncName(sb);
                        ParseFuncBody(sb);
                        return;
                    case "local":
                        Emit(sb, Consume());
                        if (IsKeyword("function"))
                        {
                            Emit(sb, Consume());
                            if (Current.Kind == TokenKind.Identifier) Emit(sb, Consume());
                            ParseFuncBody(sb);
                            return;
                        }
                        ParseLocalNameList(sb);
                        if (Current.Kind == TokenKind.Assign)
                        {
                            Emit(sb, Consume());
                            ParseExprList(sb);
                        }
                        return;
                    case "return":
                        Emit(sb, Consume());
                        if (Current.Kind != TokenKind.Eof && Current.Kind != TokenKind.Semicolon && !IsBlockEndKeyword())
                            ParseExprList(sb);
                        if (Current.Kind == TokenKind.Semicolon)
                            Emit(sb, Consume());
                        return;
                }
            }

            // 赋值或函数调用语句
            sb.Append(ParseSuffixedExpr());
            while (Current.Kind == TokenKind.Comma)
            {
                Emit(sb, Consume());
                sb.Append(ParseSuffixedExpr());
            }
            if (Current.Kind == TokenKind.Assign)
            {
                Emit(sb, Consume());
                ParseExprList(sb);
            }
        }

        private void ParseLocalNameList(StringBuilder sb)
        {
            while (true)
            {
                if (Current.Kind == TokenKind.Identifier)
                    Emit(sb, Consume());
                // 剥离 Lua 5.4 局部变量属性 <const> / <close>
                if (Current.Kind == TokenKind.Lt && Peek(1).Kind == TokenKind.Identifier && Peek(2).Kind == TokenKind.Gt)
                {
                    _ = Consume();
                    _ = Consume();
                    _ = Consume();
                }
                if (Current.Kind != TokenKind.Comma)
                    break;
                Emit(sb, Consume());
            }
        }

        private void ParseFuncName(StringBuilder sb)
        {
            if (Current.Kind == TokenKind.Identifier) Emit(sb, Consume());
            while (Current.Kind == TokenKind.Dot)
            {
                Emit(sb, Consume());
                if (Current.Kind == TokenKind.Identifier) Emit(sb, Consume());
            }
            if (Current.Kind == TokenKind.Colon)
            {
                Emit(sb, Consume());
                if (Current.Kind == TokenKind.Identifier) Emit(sb, Consume());
            }
        }

        private void ParseFuncBody(StringBuilder sb)
        {
            if (Current.Kind == TokenKind.LParen)
            {
                Emit(sb, Consume());
                while (Current.Kind != TokenKind.RParen && Current.Kind != TokenKind.Eof)
                    Emit(sb, Consume());
                if (Current.Kind == TokenKind.RParen)
                    Emit(sb, Consume());
            }
            ParseBlock(sb, stopAtBlockEnd: true);
            if (IsKeyword("end"))
                Emit(sb, Consume());
        }

        private void ParseExprList(StringBuilder sb)
        {
            sb.Append(ParseExpr());
            while (Current.Kind == TokenKind.Comma)
            {
                Emit(sb, Consume());
                sb.Append(ParseExpr());
            }
        }

        // Lua 5.4 运算符优先级（由低到高）
        private string ParseExpr() => ParseOr();

        private string ParseOr()
        {
            string left = ParseAnd();
            while (IsKeyword("or"))
            {
                Token op = Consume();
                string right = ParseAnd();
                left = left + op.LeadingTrivia + op.Text + right;
            }
            return left;
        }

        private string ParseAnd()
        {
            string left = ParseComparison();
            while (IsKeyword("and"))
            {
                Token op = Consume();
                string right = ParseComparison();
                left = left + op.LeadingTrivia + op.Text + right;
            }
            return left;
        }

        private string ParseComparison()
        {
            string left = ParseBitOr();
            while (Current.Kind is TokenKind.Lt or TokenKind.Gt or TokenKind.Le or TokenKind.Ge or TokenKind.NotEq or TokenKind.EqEq)
            {
                Token op = Consume();
                string right = ParseBitOr();
                left = left + op.LeadingTrivia + op.Text + right;
            }
            return left;
        }

        private string ParseBitOr()
        {
            string left = ParseBitXor();
            while (Current.Kind == TokenKind.Pipe)
            {
                Token op = Consume();
                string right = ParseBitXor();
                left = WrapBinary("__ego_bor", left, op.LeadingTrivia, right);
            }
            return left;
        }

        private string ParseBitXor()
        {
            string left = ParseBitAnd();
            while (Current.Kind == TokenKind.Tilde)
            {
                Token op = Consume();
                string right = ParseBitAnd();
                left = WrapBinary("__ego_bxor", left, op.LeadingTrivia, right);
            }
            return left;
        }

        private string ParseBitAnd()
        {
            string left = ParseShift();
            while (Current.Kind == TokenKind.Amp)
            {
                Token op = Consume();
                string right = ParseShift();
                left = WrapBinary("__ego_band", left, op.LeadingTrivia, right);
            }
            return left;
        }

        private string ParseShift()
        {
            string left = ParseConcat();
            while (Current.Kind is TokenKind.Shl or TokenKind.Shr)
            {
                Token op = Consume();
                string fn = op.Kind == TokenKind.Shl ? "__ego_shl" : "__ego_shr";
                string right = ParseConcat();
                left = WrapBinary(fn, left, op.LeadingTrivia, right);
            }
            return left;
        }

        private string ParseConcat()
        {
            string left = ParseAddSub();
            if (Current.Kind == TokenKind.Concat)
            {
                Token op = Consume();
                string right = ParseConcat(); // 右结合
                return left + op.LeadingTrivia + op.Text + right;
            }
            return left;
        }

        private string ParseAddSub()
        {
            string left = ParseMulDiv();
            while (Current.Kind is TokenKind.Plus or TokenKind.Minus)
            {
                Token op = Consume();
                string right = ParseMulDiv();
                left = left + op.LeadingTrivia + op.Text + right;
            }
            return left;
        }

        private string ParseMulDiv()
        {
            string left = ParseUnary();
            while (Current.Kind is TokenKind.Star or TokenKind.Slash or TokenKind.FloorDiv or TokenKind.Percent)
            {
                Token op = Consume();
                string right = ParseUnary();
                left = op.Kind == TokenKind.FloorDiv
                    ? WrapBinary("__ego_idiv", left, op.LeadingTrivia, right)
                    : left + op.LeadingTrivia + op.Text + right;
            }
            return left;
        }

        private string ParseUnary()
        {
            if (Current.Kind == TokenKind.Tilde)
            {
                Token op = Consume();
                string operand = ParseUnary();
                return $"{op.LeadingTrivia}__ego_bnot({operand.TrimStart()})";
            }

            if (Current.Kind is TokenKind.Minus or TokenKind.Hash || IsKeyword("not"))
            {
                Token op = Consume();
                string operand = ParseUnary();
                return op.LeadingTrivia + op.Text + operand;
            }

            return ParsePower();
        }

        private string ParsePower()
        {
            string left = ParsePrimaryExpr();
            if (Current.Kind == TokenKind.Caret)
            {
                Token op = Consume();
                string right = ParseUnary(); // 右结合
                return left + op.LeadingTrivia + op.Text + right;
            }
            return left;
        }

        private string ParsePrimaryExpr()
        {
            if (Current.Kind is TokenKind.Number or TokenKind.String or TokenKind.Dots ||
                (Current.Kind == TokenKind.Keyword && Current.Text is "nil" or "true" or "false"))
            {
                Token t = Consume();
                return t.LeadingTrivia + t.Text;
            }

            if (IsKeyword("function"))
            {
                StringBuilder sb = new();
                Emit(sb, Consume());
                ParseFuncBody(sb);
                return sb.ToString();
            }

            if (Current.Kind == TokenKind.LBrace)
                return ParseTableConstructor();

            return ParseSuffixedExpr();
        }

        private string ParseSuffixedExpr()
        {
            StringBuilder sb = new();
            if (Current.Kind == TokenKind.LParen)
            {
                Emit(sb, Consume());
                sb.Append(ParseExpr());
                if (Current.Kind == TokenKind.RParen)
                    Emit(sb, Consume());
            }
            else if (Current.Kind == TokenKind.Identifier)
            {
                Emit(sb, Consume());
            }
            else if (Current.Kind != TokenKind.Eof)
            {
                // 容错推进避免死循环
                Emit(sb, Consume());
                return sb.ToString();
            }

            while (true)
            {
                if (Current.Kind == TokenKind.Dot)
                {
                    Emit(sb, Consume());
                    if (Current.Kind == TokenKind.Identifier)
                        Emit(sb, Consume());
                }
                else if (Current.Kind == TokenKind.LBracket)
                {
                    Emit(sb, Consume());
                    sb.Append(ParseExpr());
                    if (Current.Kind == TokenKind.RBracket)
                        Emit(sb, Consume());
                }
                else if (Current.Kind == TokenKind.Colon)
                {
                    Emit(sb, Consume());
                    if (Current.Kind == TokenKind.Identifier)
                        Emit(sb, Consume());
                    ParseCallArgs(sb);
                }
                else if (Current.Kind is TokenKind.LParen or TokenKind.String or TokenKind.LBrace)
                {
                    ParseCallArgs(sb);
                }
                else
                {
                    break;
                }
            }

            return sb.ToString();
        }

        private void ParseCallArgs(StringBuilder sb)
        {
            if (Current.Kind == TokenKind.LParen)
            {
                Emit(sb, Consume());
                if (Current.Kind != TokenKind.RParen && Current.Kind != TokenKind.Eof)
                    ParseExprList(sb);
                if (Current.Kind == TokenKind.RParen)
                    Emit(sb, Consume());
            }
            else if (Current.Kind == TokenKind.LBrace)
            {
                sb.Append(ParseTableConstructor());
            }
            else if (Current.Kind == TokenKind.String)
            {
                Emit(sb, Consume());
            }
        }

        private string ParseTableConstructor()
        {
            StringBuilder sb = new();
            Emit(sb, Consume()); // {
            while (Current.Kind != TokenKind.RBrace && Current.Kind != TokenKind.Eof)
            {
                if (Current.Kind == TokenKind.LBracket)
                {
                    Emit(sb, Consume());
                    sb.Append(ParseExpr());
                    if (Current.Kind == TokenKind.RBracket) Emit(sb, Consume());
                    if (Current.Kind == TokenKind.Assign)
                    {
                        Emit(sb, Consume());
                        sb.Append(ParseExpr());
                    }
                }
                else if (Current.Kind == TokenKind.Identifier && Peek(1).Kind == TokenKind.Assign)
                {
                    Emit(sb, Consume());
                    Emit(sb, Consume());
                    sb.Append(ParseExpr());
                }
                else
                {
                    sb.Append(ParseExpr());
                }

                if (Current.Kind is TokenKind.Comma or TokenKind.Semicolon)
                    Emit(sb, Consume());
                else
                    break;
            }
            if (Current.Kind == TokenKind.RBrace)
                Emit(sb, Consume());
            return sb.ToString();
        }

        private static void Emit(StringBuilder sb, Token token)
        {
            sb.Append(token.LeadingTrivia);
            sb.Append(token.Text);
        }

        private static string WrapBinary(string fnName, string left, string opTrivia, string right)
        {
            // 把 left 前导 trivia（含换行/缩进）留在函数调用外侧，保持精确行号与缩进结构
            int firstCode = 0;
            while (firstCode < left.Length && char.IsWhiteSpace(left[firstCode]))
                firstCode++;

            string leading = firstCode > 0 ? left[..firstCode] : string.Empty;
            string leftExpr = firstCode > 0 ? left[firstCode..] : left;
            // 若运算符前包含换行/注释，保留换行避免改变行号
            string opNewlines = ExtractNewlines(opTrivia);
            return $"{leading}{fnName}({leftExpr},{opNewlines}{right})";
        }

        private static string ExtractNewlines(string trivia)
        {
            if (trivia.IndexOf('\n') < 0)
                return string.Empty;
            StringBuilder sb = new();
            for (int i = 0; i < trivia.Length; i++)
            {
                if (trivia[i] == '\n')
                    sb.Append('\n');
            }
            return sb.ToString();
        }
    }
}
