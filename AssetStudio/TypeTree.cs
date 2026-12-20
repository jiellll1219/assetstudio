using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace AssetStudio
{
    public class TypeTree
    {
        public List<TypeTreeNode> m_Nodes;
        public byte[] m_StringBuffer;

        /// <summary>
        /// 按文件自带的 typetree 判断某个版本/厂商才有的字段是否存在（任意层级），例如 GLTextureSettings.m_TextureGroup。
        /// </summary>
        public bool HasNode(string name)
        {
            if (m_Nodes == null)
            {
                return false;
            }
            foreach (var node in m_Nodes)
            {
                if (node.m_Name == name)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// 根类型的直接字段里是否有叫 <paramref name="name"/> 的字段。
        /// 用于按文件自带的 typetree 判断某个版本才有的字段是否存在（例如 AssetBundle.m_PathFlags）。
        /// </summary>
        public bool HasRootField(string name)
        {
            if (m_Nodes == null)
            {
                return false;
            }
            for (int i = 0; i < m_Nodes.Count; i++)
            {
                var node = m_Nodes[i];
                if (node.m_Level == 1 && node.m_Name == name)
                {
                    return true;
                }
                if (i > 0 && node.m_Level == 0)
                {
                    break;
                }
            }
            return false;
        }
    }
}
