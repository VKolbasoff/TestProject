using System.IO;
using UnityEditor;
using UnityEngine;

namespace AstraBricks.EditorTools
{
    /// <summary>
    /// Unity keeps the Android keystore passwords out of the project (nothing is written to
    /// ProjectSettings.asset) and forgets them on every Editor restart, so a UI build starts to fail
    /// with "No keystore passwords were found". On Editor load this fills them from the local
    /// password file that sits next to the keystore, outside the project. Does nothing when the file
    /// is missing, the custom keystore is off, or the passwords are already set.
    /// </summary>
    [InitializeOnLoad]
    public static class KeystorePasswordLoader
    {
        const string PasswordFile = "D:/Unity/Astra Bricks/Keys/keystore_pass.txt";
        const string PasswordFileEnv = "ASTRA_KEYSTORE_PASS_FILE";
        const string PasswordPrefix = "store/key password:";

        /// <summary>
        /// Where the password file lives: the ASTRA_KEYSTORE_PASS_FILE environment variable first, so a
        /// moved project or another machine can point at its own file, then the default next to the keystore.
        /// </summary>
        static string PasswordPath
        {
            get
            {
                string fromEnv = System.Environment.GetEnvironmentVariable(PasswordFileEnv);
                return string.IsNullOrEmpty(fromEnv) ? PasswordFile : fromEnv;
            }
        }

        static KeystorePasswordLoader()
        {
            EditorApplication.delayCall += Apply;
        }

        [MenuItem("Astra Bricks/Android/Apply Keystore Passwords")]
        public static void Apply()
        {
            if (!PlayerSettings.Android.useCustomKeystore) return;
            if (string.IsNullOrEmpty(PlayerSettings.Android.keystoreName)) return;
            if (!string.IsNullOrEmpty(PlayerSettings.Android.keystorePass) &&
                !string.IsNullOrEmpty(PlayerSettings.Android.keyaliasPass)) return;
            string path = PasswordPath;
            if (!File.Exists(path)) return;

            string password = null;
            foreach (string line in File.ReadAllLines(path))
            {
                if (!line.StartsWith(PasswordPrefix)) continue;

                // Everything after the colon, with or without a space after it.
                password = line.Substring(line.IndexOf(':') + 1).Trim();
            }

            if (string.IsNullOrEmpty(password)) return;

            PlayerSettings.Android.keystorePass = password;
            PlayerSettings.Android.keyaliasPass = password;
        }
    }
}
