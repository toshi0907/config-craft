using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace ConfigCraft.Definitions
{
    /// <summary>
    /// よく使う書き方の JSON を速く解析します。結果は JavaScriptSerializer の DeserializeObject と同じです。
    /// 誤りや、JavaScriptSerializer だけが受け付ける書き方、扱いを確かめる必要がある書き方があれば解析をやめるため、
    /// その時は JavaScriptSerializer で解析し直してください。
    /// </summary>
    internal sealed class FastJsonParser
    {
        // JavaScriptSerializer の RecursionLimit の既定値より小さくする。
        private const int MaxDepth = 50;

        // 1つの設定や依存関係に書く項目の、おおよその数。
        private const int PropertyCapacity = 7;

        private readonly string _json;
        private readonly StringBuilder _text = new StringBuilder();

        // 最近読んだ項目の名前。同じ名前が何度も出てくるため、文字列を作り直さずに使う。
        private readonly string[] _names = new string[64];

        private int _index;

        // 解析をやめたら true。以後の戻り値は使わない。
        private bool _failed;

        private FastJsonParser(string json)
        {
            _json = json;
        }

        /// <returns>解析できれば true。</returns>
        public static bool TryParse(string json, out object value)
        {
            var parser = new FastJsonParser(json);
            parser.SkipSpaces();
            // 定義ファイルの一番外側は、必ずオブジェクトになる。
            value = parser.Current == '{' ? parser.ReadValue(0) : parser.Fail();
            parser.SkipSpaces();
            return !parser._failed && parser._index == json.Length;
        }

        private char Current
        {
            // 終わりに達したら、JSON に使わない文字を返す。
            get { return _index < _json.Length ? _json[_index] : '\0'; }
        }

        private object Fail()
        {
            _failed = true;
            return null;
        }

        private void SkipSpaces()
        {
            while (Current == ' ' || Current == '\r' || Current == '\n' || Current == '\t')
            {
                _index++;
            }
        }

        private bool Skip(char expected)
        {
            SkipSpaces();
            if (Current != expected)
            {
                return false;
            }
            _index++;
            return true;
        }

        private object ReadValue(int depth)
        {
            SkipSpaces();
            char c = Current;
            if (depth > MaxDepth)
            {
                return Fail();
            }
            if (c == '"')
            {
                return ReadString();
            }
            if (c == '{')
            {
                return ReadObject(depth);
            }
            if (c == '[')
            {
                return ReadArray(depth);
            }
            if (c == '-' || IsDigit(c))
            {
                return ReadNumber();
            }
            if (SkipWord("true"))
            {
                return true;
            }
            if (SkipWord("false"))
            {
                return false;
            }
            return SkipWord("null") ? null : Fail();
        }

        private bool SkipWord(string word)
        {
            if (string.CompareOrdinal(_json, _index, word, 0, word.Length) != 0)
            {
                return false;
            }
            _index += word.Length;
            return true;
        }

        private object ReadObject(int depth)
        {
            var properties = new Dictionary<string, object>(PropertyCapacity);
            _index++;
            if (Skip('}'))
            {
                return properties;
            }
            while (true)
            {
                SkipSpaces();
                string name = Current == '"' ? ReadName() : null;
                // 「__type」には、JavaScriptSerializer が特別な意味を持たせている。
                if (string.IsNullOrEmpty(name) || name == "__type" || properties.ContainsKey(name) || !Skip(':'))
                {
                    return Fail();
                }
                properties.Add(name, ReadValue(depth + 1));
                if (_failed || Skip('}'))
                {
                    return properties;
                }
                if (!Skip(','))
                {
                    return Fail();
                }
            }
        }

        private object ReadArray(int depth)
        {
            var items = new List<object>();
            _index++;
            if (Skip(']'))
            {
                return items.ToArray();
            }
            while (true)
            {
                items.Add(ReadValue(depth + 1));
                if (_failed || Skip(']'))
                {
                    return items.ToArray();
                }
                if (!Skip(','))
                {
                    return Fail();
                }
            }
        }

        private string ReadName()
        {
            int start = _index + 1;
            int end = start;
            while (end < _json.Length && _json[end] != '"' && _json[end] != '\\')
            {
                end++;
            }
            int length = end - start;
            if (length > 0 && end < _json.Length && _json[end] == '"')
            {
                int slot = (length * 7 + _json[start] * 3 + _json[end - 1]) % _names.Length;
                string name = _names[slot];
                if (name != null && name.Length == length
                    && string.CompareOrdinal(_json, start, name, 0, length) == 0)
                {
                    _index = end + 1;
                    return name;
                }
                return _names[slot] = (string)ReadString();
            }
            return (string)ReadString();
        }

        private object ReadString()
        {
            int start = ++_index;
            while (_index < _json.Length && _json[_index] != '"' && _json[_index] != '\\' && _json[_index] >= ' ')
            {
                _index++;
            }
            if (Current == '"')
            {
                return _json.Substring(start, _index++ - start);
            }

            _text.Clear();
            _text.Append(_json, start, _index - start);
            while (Current != '"')
            {
                char c = Current;
                _index++;
                if (c == '\\')
                {
                    c = ReadEscape();
                }
                else if (c < ' ')
                {
                    // 終わりに達した時も含む。
                    Fail();
                }
                if (_failed)
                {
                    return null;
                }
                _text.Append(c);
            }
            _index++;
            return _text.ToString();
        }

        private char ReadEscape()
        {
            char c = Current;
            _index++;
            switch (c)
            {
                case '"':
                case '\\':
                    return c;
                case 'b':
                    return '\b';
                case 'f':
                    return '\f';
                case 'n':
                    return '\n';
                case 'r':
                    return '\r';
                case 't':
                    return '\t';
                case 'u':
                    int code;
                    if (_index + 4 <= _json.Length
                        && int.TryParse(
                            _json.Substring(_index, 4),
                            NumberStyles.AllowHexSpecifier,
                            CultureInfo.InvariantCulture,
                            out code))
                    {
                        _index += 4;
                        return (char)code;
                    }
                    break;
            }
            // 「\/」は、JavaScriptSerializer が日時を表すために使うことがある。
            Fail();
            return '\0';
        }

        private object ReadNumber()
        {
            int start = _index;
            _index++;
            while (IsDigit(Current))
            {
                _index++;
            }
            bool hasPoint = Current == '.';
            if (hasPoint)
            {
                _index++;
                while (IsDigit(Current))
                {
                    _index++;
                }
            }
            string text = _json.Substring(start, _index - start);
            // 値の後ろに続くのは、区切りの文字だけとする。指数表記や「007」のような書き方も、ここで解析をやめる。
            char next = Current;
            int first = text[0] == '-' ? 1 : 0;
            bool hasExtraZero = first + 1 < text.Length && text[first] == '0' && text[first + 1] != '.';
            if (text.Length > NumberDefinition.MaxExactLength || hasExtraZero || !IsDigit(text[text.Length - 1])
                || !(next == ',' || next == '}' || next == ']' || next == ' ' || next == '\r' || next == '\n'
                    || next == '\t' || _index == _json.Length))
            {
                return Fail();
            }
            const NumberStyles Styles = NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint;
            int integer;
            if (!hasPoint && int.TryParse(text, Styles, CultureInfo.InvariantCulture, out integer))
            {
                return integer;
            }
            long longInteger;
            if (!hasPoint && long.TryParse(text, Styles, CultureInfo.InvariantCulture, out longInteger))
            {
                return longInteger;
            }
            decimal number;
            return decimal.TryParse(text, Styles, CultureInfo.InvariantCulture, out number) ? number : Fail();
        }

        private static bool IsDigit(char c)
        {
            return c >= '0' && c <= '9';
        }
    }
}
