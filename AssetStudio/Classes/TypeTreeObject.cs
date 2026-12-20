using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Text;
using Newtonsoft.Json;

namespace AssetStudio
{
    /// <summary>
    /// 按对象所在 SerializedFile 自带的 typetree 读取出来的对象。
    /// 用于两类情况：
    /// 1. 内置类的字段布局与文件不一致（例如 HyperGryph 改过字段顺序 / 新增字段），内置类解析抛异常时用 typetree 兜底；
    /// 2. 没有内置类的类型（例如 ShaderVariantCollection），读 typetree 以便拿到名称和 Dump 内容。
    /// m_TreeValues 是 typetree 读出的字段字典；读取中途错位时只保留错位前的字段（m_Partial = true）；
    /// 连 typetree 都读不出来时 m_TreeValues 为 null，对象仍会列出并在 m_ParseError 记录失败原因。
    /// </summary>
    public class TypeTreeObject : Object
    {
        public OrderedDictionary m_TreeValues;
        public bool m_Partial;
        public long m_BytesRead;
        public string m_ParseError;

        public override string Name => GetName(m_TreeValues);

        public TypeTreeObject(ObjectReader reader, OrderedDictionary values, string parseError, bool partial = false, long bytesRead = 0) : base(reader)
        {
            m_TreeValues = values;
            m_ParseError = parseError;
            m_Partial = partial;
            m_BytesRead = bytesRead;
        }

        public override OrderedDictionary ToType()
        {
            return m_TreeValues;
        }

        /// <summary>
        /// 安全 Dump：只用兜底已解析出的字段，绝不重读对象数据流（partial 对象重读会在错位的尾部
        /// ——例如 Shader 的 compressedBlob / subShaderBlobs——跑几十秒垃圾循环或抛错）。
        /// Shader 额外给出 m_ParsedForm 的名称 / 属性数 / pass 数等元信息；长字节数组折叠成占位符。
        /// </summary>
        public override string Dump()
        {
            var sb = new StringBuilder();
            if (m_TreeValues == null)
            {
                sb.AppendLine($"[{type}] (PathID {m_PathID}) typetree 兜底解析失败，没有可用字段；不再重读对象数据，避免在错位数据上卡死。");
                sb.AppendLine(m_ParseError);
                return sb.ToString();
            }
            if (m_TreeValues["m_ParsedForm"] is OrderedDictionary parsedForm)
            {
                sb.AppendLine($"m_ParsedForm.m_Name = {parsedForm["m_Name"]}");
                if (parsedForm["m_PropInfo"] is OrderedDictionary propInfo && propInfo["m_Props"] is List<object> props)
                {
                    sb.AppendLine($"m_ParsedForm.m_PropInfo: {props.Count} properties");
                }
                if (parsedForm["m_Passes"] is List<object> passes)
                {
                    sb.AppendLine($"m_ParsedForm.m_Passes: {passes.Count} passes");
                }
            }
            sb.AppendLine("--- parsed fields (JSON) ---");
            sb.AppendLine(JsonConvert.SerializeObject(m_TreeValues, Formatting.Indented, new TruncatedBytesJsonConverter()));
            return sb.ToString();
        }

        /// <summary>长 byte[]（blob / TypelessData）折叠成占位符，避免几 MB 的 base64 刷进预览框。</summary>
        private sealed class TruncatedBytesJsonConverter : JsonConverter
        {
            public override void WriteJson(JsonWriter writer, object value, JsonSerializer serializer)
            {
                var bytes = (byte[])value;
                writer.WriteValue(bytes.Length > 256 ? $"[{bytes.Length} bytes]" : Convert.ToBase64String(bytes));
            }

            public override object ReadJson(JsonReader reader, Type objectType, object existingValue, JsonSerializer serializer)
                => throw new NotSupportedException();

            public override bool CanConvert(Type objectType) => objectType == typeof(byte[]);
        }

        private static string GetName(OrderedDictionary values)
        {
            if (values == null)
            {
                return string.Empty;
            }
            if (values["m_Name"] is string name && !string.IsNullOrEmpty(name))
            {
                return name;
            }
            // Shader（Unity 2021.3）：根上的 m_Name 为空，名称在 m_ParsedForm.m_Name
            if (values["m_ParsedForm"] is OrderedDictionary parsedForm
                && parsedForm["m_Name"] is string parsedName && !string.IsNullOrEmpty(parsedName))
            {
                return parsedName;
            }
            return string.Empty;
        }
    }
}
