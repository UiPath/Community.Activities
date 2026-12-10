using Renci.SshNet;
using System;
using System.Collections.Generic;
using System.Linq;

namespace UiPath.FTP.Fips
{
    /// <summary>
    /// The SSH algorithms an SFTP connection may use when the operating system is in FIPS mode.
    /// </summary>
    /// <remarks>
    /// Only FIPS approved algorithms that the SSH library runs on the operating system's cryptography are listed.
    /// The list is an allow-list: an algorithm that a later library version adds stays off until it is reviewed and added here.
    /// Extensions (<see cref="Extensibility.ISftpCryptoExtension"/>) are not used in FIPS mode at all, so their algorithms,
    /// including any replacement of a listed name, never reach the connection.
    /// </remarks>
    internal static class SftpFipsPolicy
    {
        internal static readonly IReadOnlyCollection<string> KeyExchanges = new HashSet<string>(StringComparer.Ordinal)
        {
            "ecdh-sha2-nistp256",
            "ecdh-sha2-nistp384",
            "ecdh-sha2-nistp521",
        };

        internal static readonly IReadOnlyCollection<string> Ciphers = new HashSet<string>(StringComparer.Ordinal)
        {
            "aes128-ctr",
            "aes192-ctr",
            "aes256-ctr",
            "aes128-gcm@openssh.com",
            "aes256-gcm@openssh.com",
            "aes128-cbc",
            "aes192-cbc",
            "aes256-cbc",
        };

        internal static readonly IReadOnlyCollection<string> Macs = new HashSet<string>(StringComparer.Ordinal)
        {
            "hmac-sha2-256",
            "hmac-sha2-512",
            "hmac-sha2-256-etm@openssh.com",
            "hmac-sha2-512-etm@openssh.com",
        };

        internal static readonly IReadOnlyCollection<string> HostKeys = new HashSet<string>(StringComparer.Ordinal)
        {
            "ecdsa-sha2-nistp256",
            "ecdsa-sha2-nistp384",
            "ecdsa-sha2-nistp521",
            "rsa-sha2-256",
            "rsa-sha2-512",
            "ecdsa-sha2-nistp256-cert-v01@openssh.com",
            "ecdsa-sha2-nistp384-cert-v01@openssh.com",
            "ecdsa-sha2-nistp521-cert-v01@openssh.com",
            "rsa-sha2-256-cert-v01@openssh.com",
            "rsa-sha2-512-cert-v01@openssh.com",
        };

        /// <summary>
        /// Removes every key exchange, cipher, MAC and host key algorithm that is not allowed in FIPS mode.
        /// </summary>
        /// <returns>The names of the removed algorithms, in the order the connection listed them.</returns>
        public static IReadOnlyList<string> Restrict(ConnectionInfo connectionInfo)
        {
            if (connectionInfo == null)
            {
                throw new ArgumentNullException(nameof(connectionInfo));
            }

            var removed = new List<string>();
            RemoveNotAllowed(connectionInfo.KeyExchangeAlgorithms, KeyExchanges, removed);
            RemoveNotAllowed(connectionInfo.Encryptions, Ciphers, removed);
            RemoveNotAllowed(connectionInfo.HmacAlgorithms, Macs, removed);
            RemoveNotAllowed(connectionInfo.HostKeyAlgorithms, HostKeys, removed);
            return removed;
        }

        private static void RemoveNotAllowed<TValue>(IDictionary<string, TValue> algorithms, IReadOnlyCollection<string> allowed, List<string> removed)
        {
            foreach (var name in algorithms.Keys.Where(name => !allowed.Contains(name)).ToArray())
            {
                algorithms.Remove(name);
                removed.Add(name);
            }
        }
    }
}
