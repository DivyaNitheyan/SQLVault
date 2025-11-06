using Microsoft.AspNetCore.Mvc;

namespace SQLVault.API.Controllers
{
    [ApiController]
    [Route("[controller]")]
    public class PortalController : ControllerBase
    {
        [HttpGet]
        public IActionResult GetPortal()
        {
            string html = @"
<!DOCTYPE html>
<html>
<head>
    <title>SQLVault - Self-Service Decryption Portal</title>
    <style>
        body { font-family: Arial, sans-serif; margin: 40px; background: #f5f5f5; }
        .container { max-width: 600px; margin: 0 auto; background: white; padding: 30px; border-radius: 10px; box-shadow: 0 2px 10px rgba(0,0,0,0.1); }
        .header { text-align: center; margin-bottom: 30px; }
        .form-group { margin-bottom: 20px; }
        label { display: block; margin-bottom: 5px; font-weight: bold; color: #333; }
        input, select { width: 100%; padding: 10px; border: 1px solid #ddd; border-radius: 5px; font-size: 14px; }
        button { background: #007cba; color: white; padding: 12px 30px; border: none; border-radius: 5px; cursor: pointer; font-size: 16px; width: 100%; }
        button:hover { background: #005a87; }
        .result { margin-top: 20px; padding: 15px; border-radius: 5px; }
        .success { background: #d4edda; color: #155724; border: 1px solid #c3e6cb; }
        .error { background: #f8d7da; color: #721c24; border: 1px solid #f5c6cb; }
        .info { background: #d1ecf1; color: #0c5460; border: 1px solid #bee5eb; }
        .key-id-example { font-size: 12px; color: #666; margin-top: 5px; }
    </style>
</head>
<body>
    <div class='container'>
        <div class='header'>
            <h1>SQLVault Decryption Portal</h1>
            <p>Upload encrypted backup file and enter Key ID to decrypt</p>
        </div>
        
        <form id='decryptForm' enctype='multipart/form-data'>
            <div class='form-group'>
                <label for='encryptedFile'>Encrypted Backup File:</label>
                <input type='file' id='encryptedFile' name='encryptedFile' accept='.encrypted' required>
            </div>
            
            <div class='form-group'>
                <label for='encryptionKey'>Encryption Key:</label>
                <input type='text' id='encryptionKey' name='encryptionKey' placeholder='Paste the encryption key from backup logs' required>
                <div class='key-id-example'>Copy the encryption key shown in the backup operation logs</div>
            </div>
            
            <button type='submit'>Decrypt Backup</button>
        </form>
        
        <div id='result'></div>
        
        <div class='info' style='margin-top: 30px; padding: 15px;'>
            <h3>How to Use:</h3>
            <ol>
                <li>Take a backup using SQLVault Agent</li>
                <li>Note the <strong>Key ID</strong> shown in the backup logs</li>
                <li>Upload the encrypted backup file (.encrypted)</li>
                <li>Enter the Key ID</li>
                <li>Click Decrypt - file will download automatically</li>
            </ol>
            <p><strong>Note:</strong> Each backup has a unique key. Key IDs cannot be reused.</p>
        </div>
    </div>
    
    <script>
        document.getElementById('decryptForm').addEventListener('submit', async function(e) {
            e.preventDefault();
            
            const formData = new FormData();
            formData.append('EncryptedFile', document.getElementById('encryptedFile').files[0]);
            formData.append('EncryptionKey', document.getElementById('encryptionKey').value);
            
            const resultDiv = document.getElementById('result');
            resultDiv.innerHTML = '<div class=""info"">Decrypting... Please wait.</div>';
            
            try {
                const response = await fetch('/api/decrypt/decrypt-file', {
                    method: 'POST',
                    body: formData
                });
                
                if (response.ok) {
                    // Download the file
                    const blob = await response.blob();
                    const url = window.URL.createObjectURL(blob);
                    const a = document.createElement('a');
                    a.style.display = 'none';
                    a.href = url;
                    a.download = 'decrypted_backup.bak';
                    document.body.appendChild(a);
                    a.click();
                    window.URL.revokeObjectURL(url);
                    
                    resultDiv.innerHTML = '<div class=""success"">Backup decrypted successfully! Download started.</div>';
                } else {
                    const error = await response.json();
                    resultDiv.innerHTML = '<div class=""error"">❌ ' + error.error + '</div>';
                }
            } catch (error) {
                resultDiv.innerHTML = '<div class=""error"">❌ Network error: ' + error.message + '</div>';
            }
        });
    </script>
</body>
</html>";

            return Content(html, "text/html");
        }
    }
}