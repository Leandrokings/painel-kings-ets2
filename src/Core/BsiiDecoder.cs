// BSII (ETS2/ATS binary SII) -> SiiNunit plain text converter.
// Faithful C# port of ~/workspace/ets2-save/bsii.py, which is itself a port of
// github.com/avoinescu/ets2-decrypt (bsii package), originally DecryptTruck (Rust, MIT).
// All decoded byte-strings are carried as Latin1 strings so bytes round-trip 1:1.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;

namespace PainelKings.Core
{
    public static class BsiiDecoder
    {
        private static readonly Encoding Latin1 = Encoding.Latin1;
        private const string CharTable = "0123456789abcdefghijklmnopqrstuvwxyz_";

        // data types
        private const int T_UTF8 = 1, T_ARR_UTF8 = 2, T_ENC = 3, T_ARR_ENC = 4, T_SINGLE = 5, T_ARR_SINGLE = 6;
        private const int T_VEC2 = 7, T_ARR_VEC2 = 8, T_VEC3 = 9, T_ARR_VEC3 = 10, T_VEC3I = 17, T_ARR_VEC3I = 18;
        private const int T_VEC4 = 23, T_ARR_VEC4 = 24, T_VEC8 = 25, T_ARR_VEC8 = 26, T_I32 = 37, T_ARR_I32 = 38;
        private const int T_U32 = 39, T_ARR_U32 = 40, T_I16 = 41, T_ARR_I16 = 42, T_U16 = 43, T_ARR_U16 = 44;
        private const int T_U32B = 47, T_I64 = 49, T_ARR_I64 = 50, T_U64 = 51, T_ARR_U64 = 52, T_BOOL = 53;
        private const int T_ARR_BOOL = 54, T_ORDINAL = 55, T_ID = 57, T_ARR_IDA = 58, T_ID2 = 59, T_ARR_IDC = 60;
        private const int T_ID3 = 61, T_ARR_IDE = 62, T_ARR_VEC2I = 65;

        private static readonly HashSet<int> ArrayTypes = new HashSet<int>
        {
            T_ARR_BOOL, T_ARR_ENC, T_ARR_IDA, T_ARR_IDC, T_ARR_IDE, T_ARR_I32,
            T_ARR_I64, T_ARR_I16, T_ARR_SINGLE, T_ARR_U16, T_ARR_U32, T_ARR_U64,
            T_ARR_UTF8, T_ARR_VEC2, T_ARR_VEC3, T_ARR_VEC4, T_ARR_VEC8, T_ARR_VEC3I
        };

        private sealed class Cursor
        {
            private readonly byte[] _data;
            public int Pos;
            public Cursor(byte[] data) { _data = data; }
            public int Remaining => _data.Length - Pos;
            public byte[] Take(int n)
            {
                if (n < 0 || Remaining < n) throw new EndOfStreamException($"eof at {Pos} need {n}");
                var b = new byte[n];
                Array.Copy(_data, Pos, b, 0, n);
                Pos += n;
                return b;
            }
            public byte U8() => Take(1)[0];
            public ushort U16() => BitConverter.ToUInt16(Take(2), 0);
            public uint U32() => BitConverter.ToUInt32(Take(4), 0);
            public ulong U64() => BitConverter.ToUInt64(Take(8), 0);
            public short I16() => BitConverter.ToInt16(Take(2), 0);
            public int I32() => BitConverter.ToInt32(Take(4), 0);
            public long I64() => BitConverter.ToInt64(Take(8), 0);
            public float F32() => BitConverter.ToSingle(Take(4), 0);
            public bool Boolean() => U8() != 0;
            public string Utf8()
            {
                uint n = U32();
                return Latin1.GetString(Take(checked((int)n)));
            }
        }

        private static string SingleToString(float f)
        {
            uint bits = BitConverter.SingleToUInt32Bits(f);
            if (float.IsNaN(f) || float.IsInfinity(f) || Math.Abs((double)f) >= 2147483648.0)
                return "&" + bits.ToString("x8", CultureInfo.InvariantCulture);
            int i = (int)f; // truncates toward zero like Go int32(f)
            if ((float)i != f || f >= 1e7f)
                return "&" + bits.ToString("x8", CultureInfo.InvariantCulture);
            return i.ToString(CultureInfo.InvariantCulture);
        }

        private static string U32Text(uint v) => v == 0xFFFFFFFFu ? "nil" : v.ToString(CultureInfo.InvariantCulture);
        private static string U64Text(ulong v) => v == 0xFFFFFFFFFFFFFFFFul ? "nil" : v.ToString(CultureInfo.InvariantCulture);
        private static string U16Text(ushort v) => v == 0xFFFF ? "nil" : v.ToString(CultureInfo.InvariantCulture);
        private static string I16Text(short v) => v == 0x7FFF ? "nil" : v.ToString(CultureInfo.InvariantCulture);

        private static bool IntOk(string b, bool signed)
        {
            if (b.Length == 0) return false;
            int start = 0;
            if (signed)
            {
                if (b[0] == '+' || b[0] == '-') start = 1;
            }
            else
            {
                if (b[0] == '+') start = 1;
            }
            if (start >= b.Length) return false;
            for (int k = start; k < b.Length; k++)
                if (b[k] < '0' || b[k] > '9') return false;
            // range check (Python: int64 for signed, uint64 for unsigned)
            BigInteger v = BigInteger.Parse(b, CultureInfo.InvariantCulture);
            if (signed) return v >= long.MinValue && v <= long.MaxValue;
            return v >= 0 && v <= ulong.MaxValue;
        }

        private static bool IsLimited(string b)
        {
            foreach (char c in b)
            {
                bool ok = (c >= '0' && c <= '9') || (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || c == '_';
                if (!ok) return false;
            }
            return true;
        }

        private static string FmtUtf8Scalar(string b)
        {
            if (IntOk(b, true)) return b;
            if (b.Length == 0) return "\"\"";
            if (IsLimited(b)) return b;
            return "\"" + b + "\"";
        }

        private static string FmtUtf8Elem(string b)
        {
            if (IntOk(b, false)) return b;
            if (b.Length == 0) return "\"\"";
            if (IsLimited(b)) return b;
            return "\"" + b + "\"";
        }

        private static readonly Dictionary<(string, string), string> OrdinalOverrides = new Dictionary<(string, string), string>
        {
            { ("part_type", "vehicle"), "unknown" },
            { ("type", "parking"), "spot" },
            { ("setup", "low_beam"), "candela_hue_saturation" },
            { ("setup", "parking"), "lumen_hue_saturation" },
            { ("dir_type", "parking"), "wide" },
            { ("dir_type", "low_beam"), "narrow" },
        };

        private static string FmtOrdinalOrEncoded(string fieldName, string value)
        {
            if (OrdinalOverrides.TryGetValue((fieldName, value), out string ov)) return ov;
            if (fieldName == "cut_direction" && value.Length == 0) return "forward";
            if (value.Length == 0) return "\"\"";
            return value;
        }

        private static string DecodeEncoded(ulong v)
        {
            var sb = new StringBuilder();
            while (v != 0)
            {
                int idx = (int)(v % 38) - 1;
                v /= 38;
                if (idx >= 0 && idx < CharTable.Length)
                    sb.Append(CharTable[idx]);
            }
            return sb.ToString();
        }

        private static string LStripZeros(string s)
        {
            int i = 0;
            while (i < s.Length && s[i] == '0') i++;
            return s.Substring(i);
        }

        private static string DecodeNameless(ulong address)
        {
            byte[] data = BitConverter.GetBytes(address); // little-endian, 8 bytes
            string value = "";
            string cur = "";
            for (int i = 0; i < data.Length; i++)
            {
                if (i % 2 == 0 && i > 0)
                {
                    if (i >= data.Length - 2)
                        cur = LStripZeros(cur);
                    if (cur.Length != 0)
                        value = cur + "." + value;
                    cur = "";
                }
                cur = data[i].ToString("x2", CultureInfo.InvariantCulture) + cur;
                if (i == data.Length - 1)
                {
                    cur = LStripZeros(cur);
                    if (cur.Length != 0)
                        value = cur + "." + value;
                    cur = "";
                }
            }
            if (value.EndsWith(".", StringComparison.Ordinal)) value = value.Substring(0, value.Length - 1);
            return "_nameless." + value;
        }

        private static string DecodeId(Cursor c)
        {
            byte pc = c.U8();
            if (pc == 0xFF)
                return DecodeNameless(c.U64());
            var parts = new List<string>();
            for (int i = 0; i < pc; i++)
                parts.Add(DecodeEncoded(c.U64()));
            if (pc == 0) return "null";
            return string.Join(".", parts);
        }

        private static float[] ReadVec(Cursor c, int n)
        {
            var v = new float[n];
            for (int i = 0; i < n; i++) v[i] = c.F32();
            return v;
        }

        private static float[] Vec8Decode(Cursor c)
        {
            float[] vals = ReadVec(c, 8);
            long bias = (long)(double)vals[3]; // int64(float32) truncates toward zero
            long bits = (bias & 0xFFF) - 2048;
            bits <<= 9;
            float a = vals[0] + (float)bits; // float32 addition
            long bits2 = ((bias >> 12) & 0xFFF) - 2048;
            bits2 <<= 9;
            float cc = vals[2] + (float)bits2;
            return new[] { a, vals[1], cc, vals[3], vals[4], vals[5], vals[6], vals[7] };
        }

        private static string S(float x) => SingleToString(x);

        private static List<string> DecodeArray(Cursor c, Func<Cursor, string> one)
        {
            uint n = c.U32();
            var list = new List<string>();
            for (uint i = 0; i < n; i++) list.Add(one(c));
            return list;
        }

        private static string DecodeOrdinal(Cursor c, Dictionary<uint, string> ordinals, string fieldName)
        {
            uint idx = c.U32();
            if (fieldName == "lashing_method" || fieldName == "lashing_gear_type")
                return "none";
            return ordinals.TryGetValue(idx, out string v) ? v : "";
        }

        private static List<string> DecodeField(Cursor c, int t, uint version, Dictionary<uint, string> ordinals, string fieldName)
        {
            switch (t)
            {
                case T_UTF8:
                    return new List<string> { FmtUtf8Scalar(c.Utf8()) };
                case T_ARR_UTF8:
                    return DecodeArray(c, cc => FmtUtf8Elem(cc.Utf8()));
                case T_ENC:
                case T_ORDINAL:
                    {
                        string val = t == T_ORDINAL ? DecodeOrdinal(c, ordinals, fieldName) : DecodeEncoded(c.U64());
                        return new List<string> { FmtOrdinalOrEncoded(fieldName, val) };
                    }
                case T_ARR_ENC:
                    return DecodeArray(c, cc => DecodeEncoded(cc.U64()));
                case T_SINGLE:
                    return new List<string> { S(c.F32()) };
                case T_ARR_SINGLE:
                    return DecodeArray(c, cc => S(cc.F32()));
                case T_VEC2:
                    {
                        float[] v = ReadVec(c, 2);
                        return new List<string> { "(" + S(v[0]) + ", " + S(v[1]) + ")" };
                    }
                case T_ARR_VEC2:
                    return DecodeArray(c, cc => { float[] v = ReadVec(cc, 2); return "(" + S(v[0]) + ", " + S(v[1]) + ")"; });
                case T_VEC3:
                    {
                        float[] v = ReadVec(c, 3);
                        return new List<string> { "(" + S(v[0]) + ", " + S(v[1]) + ", " + S(v[2]) + ")" };
                    }
                case T_ARR_VEC3:
                    return DecodeArray(c, cc => { float[] v = ReadVec(cc, 3); return "(" + S(v[0]) + ", " + S(v[1]) + ", " + S(v[2]) + ")"; });
                case T_VEC3I:
                    {
                        int a = c.I32(), b = c.I32(), d = c.I32();
                        return new List<string> { string.Format(CultureInfo.InvariantCulture, "({0}, {1}, {2})", a, b, d) };
                    }
                case T_ARR_VEC3I:
                    return DecodeArray(c, cc => string.Format(CultureInfo.InvariantCulture, "({0}, {1}, {2})", cc.I32(), cc.I32(), cc.I32()));
                case T_VEC4:
                    {
                        float[] v = ReadVec(c, 4);
                        return new List<string> { "(" + S(v[0]) + "; " + S(v[1]) + ", " + S(v[2]) + ", " + S(v[3]) + ")" };
                    }
                case T_ARR_VEC4:
                    return DecodeArray(c, cc => { float[] v = ReadVec(cc, 4); return "(" + S(v[0]) + "; " + S(v[1]) + ", " + S(v[2]) + ", " + S(v[3]) + ")"; });
                case T_VEC8:
                    if (version == 1)
                    {
                        float[] v = ReadVec(c, 7);
                        return new List<string> { "(" + S(v[0]) + ", " + S(v[1]) + ", " + S(v[2]) + ") (" + S(v[3]) + "; " + S(v[4]) + ", " + S(v[5]) + ", " + S(v[6]) + ")" };
                    }
                    {
                        float[] v = Vec8Decode(c);
                        return new List<string> { "(" + S(v[0]) + ", " + S(v[1]) + ", " + S(v[2]) + ") (" + S(v[4]) + "; " + S(v[5]) + ", " + S(v[6]) + ", " + S(v[7]) + ")" };
                    }
                case T_ARR_VEC8:
                    if (version == 1)
                        return DecodeArray(c, cc => { float[] v = ReadVec(cc, 7); return "(" + S(v[0]) + ", " + S(v[1]) + ", " + S(v[2]) + ") (" + S(v[3]) + "; " + S(v[4]) + ", " + S(v[5]) + ", " + S(v[6]) + ")"; });
                    return DecodeArray(c, cc => { float[] v = Vec8Decode(cc); return "(" + S(v[0]) + ", " + S(v[1]) + ", " + S(v[2]) + ") (" + S(v[4]) + "; " + S(v[5]) + ", " + S(v[6]) + ", " + S(v[7]) + ")"; });
                case T_I32:
                    return new List<string> { c.I32().ToString(CultureInfo.InvariantCulture) };
                case T_ARR_I32:
                    return DecodeArray(c, cc => cc.I32().ToString(CultureInfo.InvariantCulture));
                case T_U32:
                case T_U32B:
                    return new List<string> { U32Text(c.U32()) };
                case T_ARR_U32:
                    return DecodeArray(c, cc => U32Text(cc.U32()));
                case T_I16:
                    return new List<string> { I16Text(c.I16()) };
                case T_ARR_I16:
                    return DecodeArray(c, cc => cc.I16().ToString(CultureInfo.InvariantCulture));
                case T_U16:
                    return new List<string> { U16Text(c.U16()) };
                case T_ARR_U16:
                    return DecodeArray(c, cc => cc.U16().ToString(CultureInfo.InvariantCulture));
                case T_I64:
                    return new List<string> { c.I64().ToString(CultureInfo.InvariantCulture) };
                case T_ARR_I64:
                    return DecodeArray(c, cc => cc.I64().ToString(CultureInfo.InvariantCulture));
                case T_U64:
                    return new List<string> { U64Text(c.U64()) };
                case T_ARR_U64:
                    // bsii.py quirk: array elements print the raw value, no "nil" sentinel
                    return DecodeArray(c, cc => cc.U64().ToString(CultureInfo.InvariantCulture));
                case T_BOOL:
                    return new List<string> { c.Boolean() ? "true" : "false" };
                case T_ARR_BOOL:
                    return DecodeArray(c, cc => cc.Boolean() ? "true" : "false");
                case T_ID:
                case T_ID2:
                case T_ID3:
                    return new List<string> { DecodeId(c) };
                case T_ARR_IDA:
                case T_ARR_IDC:
                case T_ARR_IDE:
                    return DecodeArray(c, cc => DecodeId(cc));
                case T_ARR_VEC2I:
                    {
                        int a = c.I32(), b = c.I32();
                        return new List<string> { string.Format(CultureInfo.InvariantCulture, "({0}, {1})", a, b) };
                    }
                default:
                    throw new InvalidDataException($"unknown BSII data type {t}");
            }
        }

        private static Dictionary<uint, string> ReadOrdinalList(Cursor c)
        {
            uint n = c.U32();
            var m = new Dictionary<uint, string>();
            for (uint i = 0; i < n; i++)
            {
                uint o = c.U32();
                m[o] = c.Utf8();
            }
            return m;
        }

        private sealed class StructureDecl
        {
            public uint Sid;
            public string Name;
            public List<(string Name, int Type)> Fields;
            public Dictionary<uint, string> Ordinals;
        }

        private static StructureDecl ReadStructureBlock(Cursor c)
        {
            bool valid = c.Boolean();
            if (!valid) return null;
            uint sid = c.U32();
            string name = c.Utf8();
            var fields = new List<(string, int)>();
            Dictionary<uint, string> ordinals = null;
            while (true)
            {
                uint t = c.U32();
                if (t == 0) break;
                string fname = c.Utf8();
                Dictionary<uint, string> o = null;
                if (t == T_ORDINAL)
                    o = ReadOrdinalList(c);
                fields.Add((fname, (int)t));
                if (t == T_ORDINAL && ordinals == null)
                    ordinals = o;
            }
            return new StructureDecl { Sid = sid, Name = name, Fields = fields, Ordinals = ordinals ?? new Dictionary<uint, string>() };
        }

        /// <summary>Decode a BSII payload into SiiNunit text (Latin1 string, byte-faithful).</summary>
        public static string Decode(byte[] raw)
        {
            var c = new Cursor(raw);
            string sig = Latin1.GetString(c.Take(4));
            if (sig != "BSII") throw new InvalidDataException("assinatura BSII inválida");
            uint version = c.U32();
            if (version < 1 || version > 3) throw new InvalidDataException($"versão BSII não suportada: {version}");

            var structures = new Dictionary<uint, StructureDecl>();
            uint blockType;
            // phase 1: structure blocks
            while (true)
            {
                if (c.Remaining <= 0) throw new EndOfStreamException("eof in structure phase");
                blockType = c.U32();
                if (blockType != 0) break;
                StructureDecl decl = ReadStructureBlock(c);
                if (decl == null) continue;
                if (!structures.ContainsKey(decl.Sid))
                    structures[decl.Sid] = decl;
            }
            // phase 2: data blocks
            var blocks = new List<(string Name, string Uid, List<(string FName, int FType, List<string> Texts)> Fields)>();
            bool first = true;
            while (true)
            {
                if (c.Remaining <= 0) break;
                if (first) first = false;
                else blockType = c.U32();
                if (blockType == 0)
                {
                    bool valid = c.Boolean();
                    if (!valid) break;
                }
                if (!structures.TryGetValue(blockType, out StructureDecl st))
                    throw new InvalidDataException($"estrutura desconhecida: {blockType}");
                string uid = DecodeId(c);
                var fb = new List<(string, int, List<string>)>();
                foreach ((string fname, int ftype) in st.Fields)
                    fb.Add((fname, ftype, DecodeField(c, ftype, version, st.Ordinals, fname)));
                blocks.Add((st.Name, uid, fb));
            }
            // serialize
            var sb = new StringBuilder();
            sb.Append("SiiNunit\n{\n");
            foreach ((string name, string uid, var fb) in blocks)
            {
                if (name.Length == 0 || uid.Length == 0) continue;
                sb.Append(name).Append(" : ").Append(uid).Append(" {\n");
                foreach ((string fname, int ftype, List<string> texts) in fb)
                {
                    if (ftype == 0) continue;
                    if (!ArrayTypes.Contains(ftype))
                    {
                        sb.Append(' ').Append(fname).Append(": ").Append(texts[0]).Append('\n');
                    }
                    else
                    {
                        sb.Append(' ').Append(fname).Append(": ").Append(texts.Count).Append('\n');
                        for (int i = 0; i < texts.Count; i++)
                            sb.Append(' ').Append(fname).Append('[').Append(i).Append("]: ").Append(texts[i]).Append('\n');
                    }
                }
                sb.Append("}\n\n");
            }
            sb.Append('}');
            return sb.ToString();
        }
    }
}
