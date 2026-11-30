using System.Collections.Concurrent;
using System.Globalization;

namespace LearnBackend.Common.Conditions;

/// <summary>
/// Bộ biên dịch & thực thi biểu thức điều kiện Data-driven lấy cảm hứng từ ET (cn.etetet.conditionexpr):
/// - Cho phép cấu hình trực tiếp trong JSON MasterData:
///     "player.level >= 2 && stage.cleared('stage_1_2')"
///     "guild.joined && (player.arenaRating >= 1050 || hero.maxLevel >= 3)"
/// - Biên dịch chuỗi thành cây cú pháp bất biến (AST) 1 lần duy nhất rồi cache O(1) an toàn đa luồng.
/// - Có hàm ValidateOrThrow() gọi lúc nạp MasterData để bắt lỗi cú pháp ngay khi khởi động server.
/// </summary>
public static class ConditionEvaluator
{
    private static readonly ConcurrentDictionary<string, BoolNode> CompiledCache = new(StringComparer.Ordinal);

    public static bool Evaluate(string? expression, IConditionContext context)
    {
        if (string.IsNullOrWhiteSpace(expression))
            return true;

        ArgumentNullException.ThrowIfNull(context);
        var ast = Compile(expression);
        return ast.Evaluate(context);
    }

    public static void ValidateOrThrow(string? expression, string sourceLabel)
    {
        if (string.IsNullOrWhiteSpace(expression))
            return;

        try
        {
            _ = Compile(expression);
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException(
                $"Biểu thức điều kiện không hợp lệ tại [{sourceLabel}]: \"{expression}\" -> {ex.Message}", ex);
        }
    }

    private static BoolNode Compile(string expression)
    {
        var trimmed = expression.Trim();
        return CompiledCache.GetOrAdd(trimmed, static expr =>
        {
            var tokens = Tokenize(expr);
            var parser = new Parser(tokens);
            var root = parser.ParseRoot();
            return root;
        });
    }

    // --- Tokenizer ---

    private enum TokenKind
    {
        Identifier,
        Number,
        String,
        True,
        False,
        And,        // &&
        Or,         // ||
        Not,        // !
        Eq,         // ==
        Neq,        // !=
        Gte,        // >=
        Lte,        // <=
        Gt,         // >
        Lt,         // <
        LParen,     // (
        RParen,     // )
        Comma,      // ,
        Eof
    }

    private readonly record struct Token(TokenKind Kind, string Lexeme, double NumberVal, int Position);

    private static List<Token> Tokenize(string input)
    {
        var tokens = new List<Token>();
        var i = 0;

        while (i < input.Length)
        {
            var ch = input[i];
            if (char.IsWhiteSpace(ch))
            {
                i++;
                continue;
            }

            if (ch == '(') { tokens.Add(new(TokenKind.LParen, "(", 0, i++)); continue; }
            if (ch == ')') { tokens.Add(new(TokenKind.RParen, ")", 0, i++)); continue; }
            if (ch == ',') { tokens.Add(new(TokenKind.Comma, ",", 0, i++)); continue; }

            if (ch == '&' && i + 1 < input.Length && input[i + 1] == '&')
            {
                tokens.Add(new(TokenKind.And, "&&", 0, i));
                i += 2;
                continue;
            }

            if (ch == '|' && i + 1 < input.Length && input[i + 1] == '|')
            {
                tokens.Add(new(TokenKind.Or, "||", 0, i));
                i += 2;
                continue;
            }

            if (ch == '=' && i + 1 < input.Length && input[i + 1] == '=')
            {
                tokens.Add(new(TokenKind.Eq, "==", 0, i));
                i += 2;
                continue;
            }

            if (ch == '!' && i + 1 < input.Length && input[i + 1] == '=')
            {
                tokens.Add(new(TokenKind.Neq, "!=", 0, i));
                i += 2;
                continue;
            }

            if (ch == '!')
            {
                tokens.Add(new(TokenKind.Not, "!", 0, i++));
                continue;
            }

            if (ch == '>' && i + 1 < input.Length && input[i + 1] == '=')
            {
                tokens.Add(new(TokenKind.Gte, ">=", 0, i));
                i += 2;
                continue;
            }

            if (ch == '<' && i + 1 < input.Length && input[i + 1] == '=')
            {
                tokens.Add(new(TokenKind.Lte, "<=", 0, i));
                i += 2;
                continue;
            }

            if (ch == '>') { tokens.Add(new(TokenKind.Gt, ">", 0, i++)); continue; }
            if (ch == '<') { tokens.Add(new(TokenKind.Lt, "<", 0, i++)); continue; }

            // Chuỗi ký tự ('...' hoặc "...")
            if (ch is '\'' or '"')
            {
                var quote = ch;
                var start = i++;
                var startContent = i;
                while (i < input.Length && input[i] != quote) i++;
                if (i >= input.Length)
                    throw new FormatException($"Thiếu dấu đóng chuỗi {quote} tại vị trí {start}.");

                var str = input[startContent..i];
                i++; // skip closing quote
                tokens.Add(new(TokenKind.String, str, 0, start));
                continue;
            }

            // Số (hỗ trợ cả số âm, số thực)
            if (char.IsDigit(ch) || (ch == '-' && i + 1 < input.Length && char.IsDigit(input[i + 1])))
            {
                var start = i++;
                while (i < input.Length && (char.IsDigit(input[i]) || input[i] == '.')) i++;
                var numStr = input[start..i];
                if (!double.TryParse(numStr, NumberStyles.Float, CultureInfo.InvariantCulture, out var numVal))
                    throw new FormatException($"Số không hợp lệ '{numStr}' tại vị trí {start}.");

                tokens.Add(new(TokenKind.Number, numStr, numVal, start));
                continue;
            }

            // Định danh phân tách dấu chấm (vd: player.level, stage.cleared)
            if (char.IsLetter(ch) || ch == '_')
            {
                var start = i++;
                while (i < input.Length && (char.IsLetterOrDigit(input[i]) || input[i] is '_' or '.')) i++;
                var ident = input[start..i];
                if (string.Equals(ident, "true", StringComparison.OrdinalIgnoreCase))
                    tokens.Add(new(TokenKind.True, ident, 1, start));
                else if (string.Equals(ident, "false", StringComparison.OrdinalIgnoreCase))
                    tokens.Add(new(TokenKind.False, ident, 0, start));
                else
                    tokens.Add(new(TokenKind.Identifier, ident, 0, start));
                continue;
            }

            throw new FormatException($"Ký tự không hợp lệ '{ch}' tại vị trí {i}.");
        }

        tokens.Add(new(TokenKind.Eof, string.Empty, 0, input.Length));
        return tokens;
    }

    // --- AST Nodes ---

    private abstract class BoolNode
    {
        public abstract bool Evaluate(IConditionContext ctx);
    }

    private sealed class LogicalBinaryNode(TokenKind op, BoolNode left, BoolNode right) : BoolNode
    {
        public override bool Evaluate(IConditionContext ctx) => op switch
        {
            TokenKind.And => left.Evaluate(ctx) && right.Evaluate(ctx),
            TokenKind.Or => left.Evaluate(ctx) || right.Evaluate(ctx),
            _ => throw new InvalidOperationException($"Toán tử logic không hợp lệ: {op}")
        };
    }

    private sealed class NotNode(BoolNode inner) : BoolNode
    {
        public override bool Evaluate(IConditionContext ctx) => !inner.Evaluate(ctx);
    }

    private sealed class TruthyValueNode(ValueNode valueNode) : BoolNode
    {
        public override bool Evaluate(IConditionContext ctx) => valueNode.Evaluate(ctx).AsBool();
    }

    private sealed class ComparisonNode(TokenKind op, ValueNode left, ValueNode right) : BoolNode
    {
        public override bool Evaluate(IConditionContext ctx)
        {
            var l = left.Evaluate(ctx);
            var r = right.Evaluate(ctx);

            return op switch
            {
                TokenKind.Eq => AreEqual(l, r),
                TokenKind.Neq => !AreEqual(l, r),
                TokenKind.Gt => CompareNumbers(l, r) > 0,
                TokenKind.Gte => CompareNumbers(l, r) >= 0,
                TokenKind.Lt => CompareNumbers(l, r) < 0,
                TokenKind.Lte => CompareNumbers(l, r) <= 0,
                _ => throw new InvalidOperationException($"Toán tử so sánh không hợp lệ: {op}")
            };
        }

        private static bool AreEqual(ConditionValue a, ConditionValue b)
        {
            if (a.Kind == ConditionValue.ValueKind.Null && b.Kind == ConditionValue.ValueKind.Null) return true;
            if (a.Kind == ConditionValue.ValueKind.Boolean || b.Kind == ConditionValue.ValueKind.Boolean)
                return a.AsBool() == b.AsBool();
            if (a.Kind == ConditionValue.ValueKind.Number && b.Kind == ConditionValue.ValueKind.Number)
                return Math.Abs(a.NumberValue - b.NumberValue) < 1e-9;
            if (a.Kind == ConditionValue.ValueKind.Text && b.Kind == ConditionValue.ValueKind.Text)
                return string.Equals(a.TextValue, b.TextValue, StringComparison.OrdinalIgnoreCase);

            return false;
        }

        private static int CompareNumbers(ConditionValue a, ConditionValue b)
        {
            if (a.Kind != ConditionValue.ValueKind.Number || b.Kind != ConditionValue.ValueKind.Number)
                return -1;

            return a.NumberValue.CompareTo(b.NumberValue);
        }
    }

    private abstract class ValueNode
    {
        public abstract ConditionValue Evaluate(IConditionContext ctx);
    }

    private sealed class LiteralValueNode(ConditionValue value) : ValueNode
    {
        public override ConditionValue Evaluate(IConditionContext ctx) => value;
    }

    private sealed class VariableValueNode(string path) : ValueNode
    {
        public override ConditionValue Evaluate(IConditionContext ctx) => ctx.ResolveVariable(path);
    }

    private sealed class FunctionCallValueNode(string name, List<ValueNode> argNodes) : ValueNode
    {
        public override ConditionValue Evaluate(IConditionContext ctx)
        {
            if (argNodes.Count == 0)
                return ctx.InvokeFunction(name, []);

            var evaluatedArgs = new ConditionValue[argNodes.Count];
            for (var i = 0; i < argNodes.Count; i++)
            {
                evaluatedArgs[i] = argNodes[i].Evaluate(ctx);
            }
            return ctx.InvokeFunction(name, evaluatedArgs);
        }
    }

    // --- Recursive Descent Parser ---

    private struct Parser(List<Token> tokens)
    {
        private int _pos = 0;

        private readonly Token Current => tokens[_pos];

        public BoolNode ParseRoot()
        {
            var expr = ParseOr();
            if (Current.Kind != TokenKind.Eof)
                throw new FormatException($"Dư token '{Current.Lexeme}' tại vị trí {Current.Position}.");
            return expr;
        }

        private BoolNode ParseOr()
        {
            var left = ParseAnd();
            while (Current.Kind == TokenKind.Or)
            {
                _pos++;
                var right = ParseAnd();
                left = new LogicalBinaryNode(TokenKind.Or, left, right);
            }
            return left;
        }

        private BoolNode ParseAnd()
        {
            var left = ParseUnary();
            while (Current.Kind == TokenKind.And)
            {
                _pos++;
                var right = ParseUnary();
                left = new LogicalBinaryNode(TokenKind.And, left, right);
            }
            return left;
        }

        private BoolNode ParseUnary()
        {
            if (Current.Kind == TokenKind.Not)
            {
                _pos++;
                return new NotNode(ParseUnary());
            }

            if (Current.Kind == TokenKind.LParen)
            {
                _pos++;
                var inner = ParseOr();
                Expect(TokenKind.RParen, ")");
                return inner;
            }

            var leftVal = ParseValue();

            if (Current.Kind is TokenKind.Eq or TokenKind.Neq or TokenKind.Gt or TokenKind.Gte or TokenKind.Lt or TokenKind.Lte)
            {
                var op = Current.Kind;
                _pos++;
                var rightVal = ParseValue();
                return new ComparisonNode(op, leftVal, rightVal);
            }

            return new TruthyValueNode(leftVal);
        }

        private ValueNode ParseValue()
        {
            var tok = Current;
            switch (tok.Kind)
            {
                case TokenKind.Number:
                    _pos++;
                    return new LiteralValueNode(ConditionValue.FromNumber(tok.NumberVal));

                case TokenKind.String:
                    _pos++;
                    return new LiteralValueNode(ConditionValue.FromString(tok.Lexeme));

                case TokenKind.True:
                    _pos++;
                    return new LiteralValueNode(ConditionValue.FromBool(true));

                case TokenKind.False:
                    _pos++;
                    return new LiteralValueNode(ConditionValue.FromBool(false));

                case TokenKind.Identifier:
                    _pos++;
                    if (Current.Kind == TokenKind.LParen)
                    {
                        _pos++; // consume '('
                        var args = new List<ValueNode>();
                        if (Current.Kind != TokenKind.RParen)
                        {
                            args.Add(ParseValue());
                            while (Current.Kind == TokenKind.Comma)
                            {
                                _pos++;
                                args.Add(ParseValue());
                            }
                        }
                        Expect(TokenKind.RParen, ")");
                        return new FunctionCallValueNode(tok.Lexeme, args);
                    }
                    return new VariableValueNode(tok.Lexeme);

                default:
                    throw new FormatException($"Mong đợi giá trị hoặc biến tại vị trí {tok.Position}, nhưng gặp '{tok.Lexeme}'.");
            }
        }

        private void Expect(TokenKind expected, string symbol)
        {
            if (Current.Kind != expected)
                throw new FormatException($"Thiếu '{symbol}' tại vị trí {Current.Position}.");
            _pos++;
        }
    }
}
