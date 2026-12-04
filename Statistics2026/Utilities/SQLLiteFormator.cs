using System.Text;

namespace Statistics2026.Utilities
{
    public static class SQLLiteFormatter
    {
        public static string Format( string sql, int indentSize = 4, bool uppercaseKeywords = true )
        {
            return Format<StringBuilder>( sql, indentSize, uppercaseKeywords ).ToString();
        }

        public static T Format<T>( string sql, int indentSize = 4, bool uppercaseKeywords = true )
        {
            if( typeof( T ) == typeof( string ) )
                return (T)(object)Format( sql, indentSize, uppercaseKeywords );

            if( typeof( T ) != typeof( StringBuilder ) )
                throw new NotSupportedException( $"Type {typeof( T ).Name} is not supported. Use StringBuilder or string." );

            var sb = new StringBuilder();

            if( string.IsNullOrWhiteSpace( sql ) )
                return (T)(object)sb;

            sb.EnsureCapacity( sql.Length + 64 );

            List<Token> tokens = Tokenize( sql );
            int indentLevel = 0;
            bool atLineStart = true;
            bool inSelectColumns = false;
            bool inBetween = false;

            for( int ii = 0; ii < tokens.Count; ii++ )
            {
                Token token = tokens[ ii ];
                if( token.Type == TokenType.Whitespace )
                    continue;

                if( token.Type == TokenType.Comment )
                {
                    if( !atLineStart )
                        sb.Append( ' ' );
                    sb.Append( token.Value );
                    AppendNewLine( sb, indentLevel, indentSize );
                    atLineStart = true;
                    continue;
                }

                string currentWord = token.Value;
                string combinedKeyword = currentWord;
                int consumedTokens = 0;

                // Combine multi-word keywords (2 or 3 words like "INSERT OR REPLACE", "ON CONFLICT", "LEFT JOIN")
                if( token.Type == TokenType.Word && MultiWordStarters.Contains( currentWord ) )
                {
                    int secondIdx = FindNextNonWhitespace( tokens, ii + 1 );
                    if( secondIdx != -1 && tokens[ secondIdx ].Type == TokenType.Word )
                    {
                        string twoWords = currentWord + " " + tokens[ secondIdx ].Value;
                        int thirdIdx = FindNextNonWhitespace( tokens, secondIdx + 1 );
                        if( thirdIdx != -1 && tokens[ thirdIdx ].Type == TokenType.Word )
                        {
                            string threeWords = twoWords + " " + tokens[ thirdIdx ].Value;
                            if( NewLineKeywords.Contains( threeWords ) )
                            {
                                combinedKeyword = threeWords;
                                consumedTokens = thirdIdx - ii;
                            }
                        }

                        if( consumedTokens == 0 && NewLineKeywords.Contains( twoWords ) )
                        {
                            combinedKeyword = twoWords;
                            consumedTokens = secondIdx - ii;
                        }
                    }
                }

                // Keep "BETWEEN x AND y" on the same line
                if( token.Type == TokenType.Word && combinedKeyword.Equals( "BETWEEN", StringComparison.OrdinalIgnoreCase ) )
                {
                    inBetween = true;
                }
                else if( inBetween && token.Type == TokenType.Word && combinedKeyword.Equals( "AND", StringComparison.OrdinalIgnoreCase ) )
                {
                    inBetween = false;
                    if( !atLineStart && !EndsWithOpenParenOrSpace( sb ) )
                        sb.Append( ' ' );
                    sb.Append( uppercaseKeywords ? "AND" : currentWord );
                    atLineStart = false;
                    continue;
                }

                if( token.Type == TokenType.Word && NewLineKeywords.Contains( combinedKeyword ) )
                {
                    string formattedKw = uppercaseKeywords ? combinedKeyword.ToUpperInvariant() : combinedKeyword;
                    inSelectColumns = combinedKeyword.Equals( "SELECT", StringComparison.OrdinalIgnoreCase );

                    if( !atLineStart )
                    {
                        int extraIndent = IndentedKeywords.Contains( combinedKeyword ) ? 1 : 0;
                        AppendNewLine( sb, indentLevel + extraIndent, indentSize );
                    }
                    else if( IndentedKeywords.Contains( combinedKeyword ) )
                    {
                        sb.Append( new string( ' ', indentSize ) );
                    }

                    sb.Append( formattedKw );
                    atLineStart = false;
                    ii += consumedTokens;
                    continue;
                }

                if( token.Type == TokenType.Symbol )
                {
                    if( token.Value == "(" )
                    {
                        if( !atLineStart && !EndsWithOpenParenOrSpace( sb ) )
                            sb.Append( ' ' );
                        sb.Append( '(' );
                        indentLevel++;
                        atLineStart = false;
                    }
                    else if( token.Value == ")" )
                    {
                        indentLevel = Math.Max( 0, indentLevel - 1 );
                        sb.Append( ')' );
                        atLineStart = false;
                    }
                    else if( token.Value == "," )
                    {
                        sb.Append( ',' );
                        if( inSelectColumns && indentLevel == 0 )
                        {
                            AppendNewLine( sb, indentLevel + 1, indentSize );
                            atLineStart = true;
                        }
                        else
                        {
                            atLineStart = false;
                        }
                    }
                    else if( token.Value == ";" )
                    {
                        sb.Append( ';' );
                        inBetween = false;
                        AppendNewLine( sb, 0, indentSize );
                        atLineStart = true;
                    }
                    else
                    {
                        if( !atLineStart && !EndsWithOpenParenOrSpace( sb ) )
                            sb.Append( ' ' );
                        sb.Append( token.Value );
                        atLineStart = false;
                    }
                    continue;
                }

                // Standard words, identifiers, or string literals
                if( !atLineStart && !EndsWithOpenParenOrSpace( sb ) )
                    sb.Append( ' ' );

                if( token.Type == TokenType.Word && uppercaseKeywords && AllKeywords.Contains( currentWord ) )
                    sb.Append( currentWord.ToUpperInvariant() );
                else
                    sb.Append( currentWord );

                atLineStart = false;
            }

            TrimTrailingWhitespace( sb );
            return (T)(object)sb;
        }

        private static readonly HashSet<string> NewLineKeywords = new HashSet<string>( StringComparer.OrdinalIgnoreCase )
        {
            "WITH", "WITH RECURSIVE",
            "SELECT", "FROM", "WHERE", "GROUP BY", "HAVING", "ORDER BY",
            "LIMIT", "OFFSET", "UNION", "UNION ALL", "EXCEPT", "INTERSECT",
            "INSERT INTO", "INSERT OR IGNORE INTO", "INSERT OR REPLACE INTO", "REPLACE INTO",
            "VALUES", "UPDATE", "SET", "DELETE FROM",
            "ON CONFLICT", "DO UPDATE SET", "DO NOTHING", "RETURNING",
            "INNER JOIN", "LEFT JOIN", "LEFT OUTER JOIN", "RIGHT JOIN", "FULL JOIN", "CROSS JOIN", "JOIN",
            "ON", "AND", "OR"
        };

        private static readonly HashSet<string> IndentedKeywords = new HashSet<string>( StringComparer.OrdinalIgnoreCase )
        {
            "AND", "OR", "ON", "DO UPDATE SET", "DO NOTHING"
        };

        private static readonly HashSet<string> MultiWordStarters = new HashSet<string>( StringComparer.OrdinalIgnoreCase )
        {
            "WITH", "GROUP", "ORDER", "UNION", "INSERT", "REPLACE", "DELETE",
            "ON", "DO", "INNER", "LEFT", "RIGHT", "FULL", "CROSS"
        };

        private static readonly HashSet<string> AllKeywords = new HashSet<string>( StringComparer.OrdinalIgnoreCase )
        {
            "SELECT", "DISTINCT", "FROM", "WHERE", "GROUP", "BY", "HAVING", "ORDER",
            "ASC", "DESC", "LIMIT", "OFFSET", "UNION", "ALL", "EXCEPT", "INTERSECT",
            "INSERT", "OR", "IGNORE", "REPLACE", "INTO", "VALUES", "UPDATE", "SET", "DELETE",
            "WITH", "RECURSIVE", "CONFLICT", "DO", "NOTHING", "RETURNING",
            "CREATE", "TEMP", "TEMPORARY", "TABLE", "UNIQUE", "INDEX", "VIEW", "TRIGGER",
            "DROP", "ALTER", "RENAME", "TO", "ADD", "COLUMN", "IF", "NOT", "EXISTS",
            "PRIMARY", "KEY", "AUTOINCREMENT", "FOREIGN", "REFERENCES", "DEFAULT", "CHECK",
            "COLLATE", "NOCASE", "BINARY", "RTRIM", "WITHOUT", "ROWID", "STRICT",
            "INNER", "LEFT", "RIGHT", "FULL", "OUTER", "CROSS", "JOIN", "ON", "USING",
            "AND", "IN", "IS", "NULL", "LIKE", "GLOB", "REGEXP", "MATCH", "ESCAPE",
            "BETWEEN", "CASE", "WHEN", "THEN", "ELSE", "END", "AS", "CAST",
            "BEGIN", "COMMIT", "END", "TRANSACTION", "ROLLBACK", "SAVEPOINT", "RELEASE",
            "PRAGMA", "VACUUM", "ANALYZE", "ATTACH", "DETACH", "DATABASE", "EXPLAIN", "QUERY", "PLAN",
            "COUNT", "SUM", "AVG", "MIN", "MAX", "TOTAL", "GROUP_CONCAT",
            "COALESCE", "IFNULL", "NULLIF", "IIF", "ABS", "ROUND", "LENGTH", "LOWER", "UPPER",
            "SUBSTR", "SUBSTRING", "TRIM", "LTRIM", "RTRIM", "INSTR", "PRINTF",
            "DATE", "TIME", "DATETIME", "JULIANDAY", "UNIXEPOCH", "STRFTIME",
            "JSON", "JSON_ARRAY", "JSON_OBJECT", "JSON_EXTRACT", "JSON_SET", "JSON_INSERT",
            "JSON_REPLACE", "JSON_REMOVE", "JSON_TYPE", "JSON_VALID", "JSON_EACH", "JSON_TREE"
        };

        private enum TokenType { Word, StringLiteral, Comment, Symbol, Whitespace }

        private struct Token
        {
            public TokenType Type;
            public string Value;
        }

        private static List<Token> Tokenize( string sql )
        {
            var tokens = new List<Token>();
            int idx = 0;
            int len = sql.Length;

            while( idx < len )
            {
                char ch = sql[ idx ];

                // Whitespace
                if( char.IsWhiteSpace( ch ) )
                {
                    int start = idx;
                    while( idx < len && char.IsWhiteSpace( sql[ idx ] ) )
                        idx++;
                    tokens.Add( new Token { Type = TokenType.Whitespace, Value = sql.Substring( start, idx - start ) } );
                }
                // Single-line comment --
                else if( ch == '-' && idx + 1 < len && sql[ idx + 1 ] == '-' )
                {
                    int start = idx;
                    while( idx < len && sql[ idx ] != '\n' && sql[ idx ] != '\r' )
                        idx++;
                    tokens.Add( new Token { Type = TokenType.Comment, Value = sql.Substring( start, idx - start ) } );
                }
                // Multi-line comment /* */
                else if( ch == '/' && idx + 1 < len && sql[ idx + 1 ] == '*' )
                {
                    int start = idx;
                    idx += 2;
                    while( idx + 1 < len && !( sql[ idx ] == '*' && sql[ idx + 1 ] == '/' ) )
                        idx++;
                    idx = Math.Min( len, idx + 2 );
                    tokens.Add( new Token { Type = TokenType.Comment, Value = sql.Substring( start, idx - start ) } );
                }
                // SQLite Blob literal X'...' or x'...'
                else if( ( ch == 'X' || ch == 'x' ) && idx + 1 < len && sql[ idx + 1 ] == '\'' )
                {
                    int start = idx;
                    idx += 2;
                    while( idx < len && sql[ idx ] != '\'' )
                        idx++;
                    if( idx < len )
                        idx++;
                    tokens.Add( new Token { Type = TokenType.StringLiteral, Value = sql.Substring( start, idx - start ) } );
                }
                // String or quoted identifier ('...', "...", [...], `...`)
                else if( ch == '\'' || ch == '"' || ch == '[' || ch == '`' )
                {
                    char endQuote = ch == '[' ? ']' : ch;
                    int start = idx++;
                    while( idx < len )
                    {
                        if( sql[ idx ] == endQuote )
                        {
                            idx++;
                            // Handle escaped doubled quotes ('')
                            if( idx < len && sql[ idx ] == endQuote && endQuote != ']' )
                                idx++;
                            else
                                break;
                        }
                        else
                        {
                            idx++;
                        }
                    }
                    tokens.Add( new Token { Type = TokenType.StringLiteral, Value = sql.Substring( start, idx - start ) } );
                }
                // Operators & Punctuation (including SQLite ||, ->, ->>, <<, >>, ==)
                else if( "(),;=<>!+-*/%|&~".IndexOf( ch ) >= 0 )
                {
                    int start = idx++;
                    if( idx < len )
                    {
                        char next = sql[ idx ];
                        if( ( ch == '<' && ( next == '=' || next == '>' || next == '<' ) ) ||
                            ( ch == '>' && ( next == '=' || next == '>' ) ) ||
                            ( ch == '!' && next == '=' ) ||
                            ( ch == '=' && next == '=' ) ||
                            ( ch == '|' && next == '|' ) )
                        {
                            idx++;
                        }
                        else if( ch == '-' && next == '>' )
                        {
                            idx++;
                            if( idx < len && sql[ idx ] == '>' )
                                idx++;
                        }
                    }
                    tokens.Add( new Token { Type = TokenType.Symbol, Value = sql.Substring( start, idx - start ) } );
                }
                // Words, numbers, table.column, @params, :params, $params
                else
                {
                    int start = idx;
                    while( idx < len && !char.IsWhiteSpace( sql[ idx ] ) && "(),;=<>!+-*/%|&~'\"[`".IndexOf( sql[ idx ] ) < 0 )
                        idx++;
                    tokens.Add( new Token { Type = TokenType.Word, Value = sql.Substring( start, idx - start ) } );
                }
            }

            return tokens;
        }

        private static int FindNextNonWhitespace( List<Token> tokens, int startIndex )
        {
            for( int ii = startIndex; ii < tokens.Count; ii++ )
            {
                if( tokens[ ii ].Type != TokenType.Whitespace )
                    return ii;
            }
            return -1;
        }

        private static void AppendNewLine( StringBuilder sb, int indentLevel, int indentSize )
        {
            sb.AppendLine();
            if( indentLevel > 0 )
                sb.Append( new string( ' ', indentLevel * indentSize ) );
        }

        private static bool EndsWithOpenParenOrSpace( StringBuilder sb )
        {
            if( sb.Length == 0 )
                return true;
            char last = sb[ sb.Length - 1 ];
            return last == '(' || last == ' ' || last == '\n' || last == '\r';
        }

        private static void TrimTrailingWhitespace( StringBuilder sb )
        {
            int end = sb.Length - 1;
            while( end >= 0 && char.IsWhiteSpace( sb[ end ] ) )
                end--;
            sb.Length = end + 1;
        }
    }
}