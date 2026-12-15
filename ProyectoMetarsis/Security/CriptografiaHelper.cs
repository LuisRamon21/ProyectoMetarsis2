using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace ProyectoMetarsis.Security
{
    public static class CriptografiaHelper
    {
        public static string? Encriptar(string? textoPlano, string llaveSecreta)
        {
            if (string.IsNullOrEmpty(textoPlano))
                return textoPlano;

            byte[] claveBytes = ObtenerClaveAes256Bytes(llaveSecreta);

            using var aes = Aes.Create();
            aes.KeySize = 256;
            aes.Mode = CipherMode.CBC;
            aes.Padding = PaddingMode.PKCS7;
            aes.Key = claveBytes;
            aes.GenerateIV();

            using var ms = new MemoryStream();
            ms.Write(aes.IV, 0, aes.IV.Length);

            using (var encryptor = aes.CreateEncryptor(aes.Key, aes.IV))
            using (var cs = new CryptoStream(ms, encryptor, CryptoStreamMode.Write))
            using (var sw = new StreamWriter(cs, Encoding.UTF8))
            {
                sw.Write(textoPlano);
            }

            return Convert.ToBase64String(ms.ToArray());
        }

        public static string? Desencriptar(string? textoCifrado, string llaveSecreta)
        {
            if (string.IsNullOrEmpty(textoCifrado))
                return textoCifrado;

            byte[] claveBytes = ObtenerClaveAes256Bytes(llaveSecreta);
            byte[] fullCipher = Convert.FromBase64String(textoCifrado);

            using var aes = Aes.Create();
            aes.KeySize = 256;
            aes.Mode = CipherMode.CBC;
            aes.Padding = PaddingMode.PKCS7;
            aes.Key = claveBytes;

            int ivLength = aes.BlockSize / 8; // 16 bytes para AES
            if (fullCipher.Length < ivLength)
                throw new CryptographicException("Los datos cifrados son inválidos o están incompletos.");

            byte[] iv = new byte[ivLength];
            Buffer.BlockCopy(fullCipher, 0, iv, 0, ivLength);

            using var ms = new MemoryStream();
            using (var decryptor = aes.CreateDecryptor(aes.Key, iv))
            using (var cs = new CryptoStream(ms, decryptor, CryptoStreamMode.Write))
            {
                cs.Write(fullCipher, ivLength, fullCipher.Length - ivLength);
                cs.FlushFinalBlock();
            }

            return Encoding.UTF8.GetString(ms.ToArray());
        }

        public static string? GenerarBlindIndex(string? textoPlano, string llaveSecreta)
        {
            if (string.IsNullOrWhiteSpace(textoPlano))
                return null;

            if (string.IsNullOrEmpty(llaveSecreta))
                throw new ArgumentException("La llave para Blind Index no puede estar vacía.", nameof(llaveSecreta));

            string normalizado = textoPlano.Trim().ToLowerInvariant();
            byte[] keyBytes = Encoding.UTF8.GetBytes(llaveSecreta);
            byte[] dataBytes = Encoding.UTF8.GetBytes(normalizado);

            using var hmac = new HMACSHA256(keyBytes);
            byte[] hashBytes = hmac.ComputeHash(dataBytes);

            return Convert.ToHexString(hashBytes).ToLowerInvariant();
        }

        public static string? NormalizarTelefono(string? telefono)
        {
            if (string.IsNullOrWhiteSpace(telefono))
                return null;

            string t = telefono.Trim();
            bool tienePrefijoWhatsapp = t.StartsWith("whatsapp:", StringComparison.OrdinalIgnoreCase);
            if (tienePrefijoWhatsapp)
                t = t.Substring("whatsapp:".Length).Trim();

            t = new string(t.Where(c => !char.IsWhiteSpace(c) && c != '-' && c != '(' && c != ')').ToArray());
            if (string.IsNullOrWhiteSpace(t))
                return null;

            if (!t.StartsWith("+") && t.All(char.IsDigit))
                t = "+" + t;

            return "whatsapp:" + t;
        }

        private static byte[] ObtenerClaveAes256Bytes(string llaveSecreta)
        {
            if (string.IsNullOrWhiteSpace(llaveSecreta))
                throw new ArgumentException("La llave AES no puede estar vacía.", nameof(llaveSecreta));

            // Si es hexadecimal de 64 caracteres (32 bytes), lo decodifica directamente
            if (llaveSecreta.Length == 64 && llaveSecreta.All(Uri.IsHexDigit))
            {
                return Convert.FromHexString(llaveSecreta);
            }

            // Si tiene otro formato o longitud, deriva exactamente 32 bytes (256 bits) con SHA-256
            return SHA256.HashData(Encoding.UTF8.GetBytes(llaveSecreta));
        }
    }
}
