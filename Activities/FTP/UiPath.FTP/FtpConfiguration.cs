using System;
using System.Collections.Generic;
using System.IO;
using UiPath.FTP.Extensibility;

namespace UiPath.FTP
{
    public sealed class FtpConfiguration
    {
        public static readonly char DirectorySeparator = '/';

        public string Host { get; set; }
        public int? Port { get; set; }
        public string Username { get; set; }
        public string Password { get; set; }
        public bool UseAnonymousLogin { get; set; }
        public FtpSslProtocols SslProtocols { get; set; }
        public string ClientCertificatePath { get; set; }
        public string ClientCertificatePassword { get; set; }
        public bool AcceptAllCertificates { get; set; }
        public FtpProxyType ProxyType { get; set; }
        public string ProxyServer { get; set; }
        public int? ProxyPort { get; set; }
        public string ProxyUsername { get; set; }
        public string ProxyPassword { get; set; }
        public int? Timeout { get; set; }

        /// <summary>
        /// Optional extensions that add SFTP algorithms the operating system crypto module cannot provide
        /// (for example Ed25519 or encrypted OpenSSH keys). Empty by default.
        /// </summary>
        public IList<ISftpCryptoExtension> CryptoExtensions { get; } = new List<ISftpCryptoExtension>();

        /// <summary>
        /// Gets or sets whether SFTP connections also use the built-in additional algorithms (those of version 3.1.3 that
        /// the operating system cannot provide) and the extensions that installed packages provide (assemblies that declare
        /// an <see cref="SftpCryptoExtensionAttribute"/>). The extensions in <see cref="CryptoExtensions"/> come first.
        /// Ignored when the operating system is in FIPS mode, where no extension is used. Default: <see langword="true"/>.
        /// </summary>
        public bool DiscoverCryptoExtensions { get; set; } = true;

        public FtpConfiguration(string host)
        {
            if (host == null)
            {
                throw new ArgumentNullException(nameof(host));
            }

            Host = host;
        }

        // TODO: investigate
        public static string CombinePaths(params string[] paths)
        {
            if (paths == null || paths.Length == 0)
            {
                throw new ArgumentNullException(nameof(paths));
            }

            string combined = paths[0].TrimEnd(DirectorySeparator);

            for (int i = 1; i < paths.Length; i++)
            {
                combined += DirectorySeparator + paths[i].TrimStart(DirectorySeparator);
            }

            return combined;
        }

        // TODO: investigate
        public static string GetDirectoryPath(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                throw new ArgumentNullException(nameof(path));
            }

            int fileNameStart = path.LastIndexOf(Path.GetFileName(path));

            if (fileNameStart == -1)
            {
                throw new ArgumentException(nameof(path));
            }

            return path.Substring(0, fileNameStart);
        }
    }
}
