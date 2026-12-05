using UnityEngine;
using System;
using System.Runtime.InteropServices;

namespace AmberLeaf
{
    internal static class GuildPreferences
    {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        [DllImport("advapi32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
        private static extern int RegGetValueW(IntPtr key,string subkey,string name,uint flags,out uint kind,[Out] byte[] data,ref uint count);
#endif

        internal static float Read(string name,float fallback)
        {
            if (PlayerPrefs.HasKey(name)) return PlayerPrefs.GetFloat(name,fallback);
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            // Windows Unity preferences are namespaced by product. Import just this game's
            // four slider values on their first read under the new title.
            string branch=Application.isEditor ? @"Software\Unity\UnityEditor\" : @"Software\";
            uint hash=5381;
            foreach(char c in name) hash=unchecked(hash*33)^c;
            string legacyName=name+"_h"+hash.ToString(System.Globalization.CultureInfo.InvariantCulture);
            byte[] data=new byte[8];
            uint length=(uint)data.Length;
            const uint binaryOrDword=0x18;
            var currentUser=new IntPtr(unchecked((int)0x80000001));
            if(RegGetValueW(currentUser,branch+@"Amber Leaf\Amber Leaf Guild",legacyName,binaryOrDword,out _,data,ref length)==0 &&
               (length==4 || length==8))
            {
                float value=length==4 ? BitConverter.ToSingle(data,0) : (float)BitConverter.ToDouble(data,0);
                if (!float.IsNaN(value) && !float.IsInfinity(value))
                {
                    PlayerPrefs.SetFloat(name,value);
                    return value;
                }
            }
#endif
            return fallback;
        }
    }
}
