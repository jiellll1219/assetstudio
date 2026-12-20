using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Reflection;
using System.Runtime.Serialization;

namespace AssetStudio
{
    /// <summary>
    /// HG 修改过序列化布局的 Shader（见 AssetsManager.IsHgModifiedShader）走 typetree 兜底后得到
    /// <see cref="TypeTreeObject.m_TreeValues"/> 字段字典，其中 m_ParsedForm 的结构与 AssetStudio 内置的
    /// <see cref="SerializedShader"/> 类一一对应（字段名相同，只是值是字典/列表形式）。
    /// 这里按字段名把字典反射绑定回 <see cref="SerializedShader"/>，让 ShaderConverter（方舟 Shader
    /// 预览/导出走的同一条文本转换路径）可以渲染终末地 Shader 的 m_ParsedForm。
    /// 编译后的程序数据（HGSCLR blob，位于 .resS）不参与绑定，程序反汇编段会留空。
    /// 绑定失败抛异常，调用方降级回 JSON 预览。
    /// </summary>
    public static class TypeTreeShaderBinder
    {
        public static bool TryBindSerializedShader(OrderedDictionary treeValues, out SerializedShader parsedForm, out ShaderCompilerPlatform[] platforms)
        {
            parsedForm = null;
            platforms = null;
            if (treeValues == null || !(treeValues["m_ParsedForm"] is OrderedDictionary form))
            {
                return false;
            }
            try
            {
                parsedForm = (SerializedShader)Bind(form, typeof(SerializedShader));
                if (parsedForm.m_SubShaders == null || parsedForm.m_SubShaders.Count == 0)
                {
                    return false;
                }
                if (treeValues["platforms"] is IList rawPlatforms)
                {
                    var list = new List<ShaderCompilerPlatform>();
                    foreach (var platform in rawPlatforms)
                    {
                        list.Add((ShaderCompilerPlatform)Convert.ToUInt32(platform));
                    }
                    platforms = list.ToArray();
                }
                return true;
            }
            catch (Exception e)
            {
                Logger.Warning($"Shader typetree → SerializedShader bind failed: {e.Message}");
                parsedForm = null;
                return false;
            }
        }

        private static object Bind(object raw, Type targetType, string path = "")
        {
            if (raw == null)
            {
                return null;
            }
            var type = targetType;
            if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(Nullable<>))
            {
                type = Nullable.GetUnderlyingType(type);
            }
            if (type == typeof(string))
            {
                return Convert.ToString(raw);
            }
            if (type.IsEnum)
            {
                return Enum.ToObject(type, Convert.ChangeType(raw, Enum.GetUnderlyingType(type)));
            }
            if (type.IsPrimitive || type == typeof(decimal))
            {
                return Convert.ChangeType(raw, type);
            }
            if (type == typeof(byte[]))
            {
                return ToBytes(raw);
            }
            if (type.IsArray)
            {
                var elementType = type.GetElementType();
                var list = ToList(raw, path);
                var array = Array.CreateInstance(elementType, list.Count);
                for (var i = 0; i < list.Count; i++)
                {
                    array.SetValue(Bind(list[i], elementType, $"{path}[{i}]"), i);
                }
                return array;
            }
            if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(List<>))
            {
                var elementType = type.GetGenericArguments()[0];
                var list = ToList(raw, path);
                var result = (IList)Activator.CreateInstance(type);
                foreach (var element in list)
                {
                    result.Add(Bind(element, elementType, $"{path}[]"));
                }
                return result;
            }
            if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(KeyValuePair<,>))
            {
                //typetree map entries come out as KeyValuePair<object, object>
                if (raw is KeyValuePair<object, object> pair)
                {
                    var arguments = type.GetGenericArguments();
                    return Activator.CreateInstance(type, Bind(pair.Key, arguments[0], $"{path}.Key"), Bind(pair.Value, arguments[1], $"{path}.Value"));
                }
                throw new InvalidCastException($"Cannot bind {raw.GetType().Name} to KeyValuePair");
            }
            if (type == typeof(SerializedTagMap) && raw is IList rawTags)
            {
                //the typetree may read m_Tags as a map: the class holds it in one "tags" list
                var tags = (SerializedTagMap)FormatterServices.GetUninitializedObject(typeof(SerializedTagMap));
                tags.tags = new List<KeyValuePair<string, string>>();
                foreach (var element in rawTags)
                {
                    tags.tags.Add((KeyValuePair<string, string>)Bind(element, typeof(KeyValuePair<string, string>), $"{path}[]"));
                }
                return tags;
            }
            if (raw is IDictionary dict)
            {
                return BindClass(dict, type, path);
            }
            throw new InvalidCastException($"Cannot bind {raw.GetType().Name} to {type.Name} at {path}");
        }

        private static object BindClass(IDictionary dict, Type type, string path)
        {
            //the Serialized* classes only have reader constructors: allocate without running one
            var instance = FormatterServices.GetUninitializedObject(type);
            //public instance fields of the class and its bases carry the serialized data
            foreach (var field in type.GetFields(BindingFlags.Public | BindingFlags.Instance | BindingFlags.FlattenHierarchy))
            {
                if (dict.Contains(field.Name))
                {
                    field.SetValue(instance, Bind(dict[field.Name], field.FieldType, $"{path}.{field.Name}"));
                    continue;
                }
                //fixed-size arrays come out as indexed keys ("m_DefValue[0]", "rtBlend0", ...)
                if (field.FieldType.IsArray || field.FieldType == typeof(byte[])
                    || (field.FieldType.IsGenericType && field.FieldType.GetGenericTypeDefinition() == typeof(List<>)))
                {
                    var items = new List<object>();
                    for (var i = 0; ; i++)
                    {
                        if (dict.Contains($"{field.Name}[{i}]"))
                        {
                            items.Add(dict[$"{field.Name}[{i}]"]);
                        }
                        else if (dict.Contains($"{field.Name}{i}"))
                        {
                            items.Add(dict[$"{field.Name}{i}"]);
                        }
                        else
                        {
                            break;
                        }
                    }
                    if (items.Count > 0)
                    {
                        field.SetValue(instance, Bind(items, field.FieldType, $"{path}.{field.Name}"));
                    }
                }
            }
            return instance;
        }

        private static IList ToList(object raw, string path)
        {
            if (raw is IList list)
            {
                return list;
            }
            throw new InvalidCastException($"Cannot bind {raw.GetType().Name} to a list at {path}");
        }

        private static byte[] ToBytes(object raw)
        {
            switch (raw)
            {
                case byte[] bytes:
                    return bytes;
                case IList list:
                    var result = new byte[list.Count];
                    for (var i = 0; i < list.Count; i++)
                    {
                        result[i] = Convert.ToByte(list[i]);
                    }
                    return result;
                default:
                    throw new InvalidCastException($"Cannot bind {raw.GetType().Name} to byte[]");
            }
        }
    }
}
