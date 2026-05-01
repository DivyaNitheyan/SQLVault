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
            string html = @"<!DOCTYPE html>
<html>
<head>
    <title>SQLVault - Self-Service Decryption Portal</title>
    <style>
        body { font-family: Arial, sans-serif; margin: 40px; background: #f5f5f5; }
        .container { max-width: 800px; margin: 0 auto; background: white; padding: 30px; border-radius: 10px; box-shadow: 0 2px 10px rgba(0,0,0,0.1); }
        .header { text-align: center; margin-bottom: 30px; }
        .form-group { margin-bottom: 20px; }
        label { display: block; margin-bottom: 5px; font-weight: bold; color: #333; }
        input, select, textarea { width: 100%; padding: 10px; border: 1px solid #ddd; border-radius: 5px; font-size: 14px; }
        textarea { height: 80px; resize: vertical; }
        button { background: #007cba; color: white; padding: 12px 30px; border: none; border-radius: 5px; cursor: pointer; font-size: 16px; }
        button:hover { background: #005a87; }
        button:disabled { background: #cccccc; cursor: not-allowed; }
        .btn-small { padding: 8px 15px; font-size: 14px; }
        .btn-success { background: #28a745; }
        .btn-warning { background: #ffc107; color: #000; }
        .result { margin-top: 20px; padding: 15px; border-radius: 5px; }
        .success { background: #d4edda; color: #155724; border: 1px solid #c3e6cb; }
        .error { background: #f8d7da; color: #721c24; border: 1px solid #f5c6cb; }
        .info { background: #d1ecf1; color: #0c5460; border: 1px solid #bee5eb; }
        .warning { background: #fff3cd; color: #856404; border: 1px solid #ffeaa7; }
        .key-id-example { font-size: 12px; color: #666; margin-top: 5px; }
        .progress-container { margin: 20px 0; }
        .progress-bar { width: 100%; height: 20px; background: #e9ecef; border-radius: 10px; overflow: hidden; }
        .progress-fill { height: 100%; background: #007cba; width: 0%; transition: width 0.3s; }
        .progress-text { text-align: center; margin-top: 5px; font-size: 12px; }
        .tab-container { margin-bottom: 20px; }
        .tab-buttons { display: flex; border-bottom: 1px solid #ddd; }
        .tab-button { 
            padding: 10px 20px; 
            background: #f8f9fa; 
            border: 1px solid #ddd; 
            border-bottom: none; 
            cursor: pointer; 
            margin-right: 5px; 
            border-radius: 5px 5px 0 0;
            color: #333 !important; /* Always visible text */
            font-weight: 500;
        }
        .tab-button.active { 
            background: white; 
            border-color: #ddd #ddd white; 
            color: #007cba !important; /* Active tab color */
            font-weight: bold;
        }
        .tab-button:hover { 
            background: #e9ecef; 
            color: #005a87 !important; /* Hover color */
        }
        .tab-content { padding: 20px; border: 1px solid #ddd; border-top: none; border-radius: 0 0 5px 5px; }
        .tab-pane { display: none; }
        .tab-pane.active { display: block; }
        .file-list { max-height: 200px; overflow-y: auto; border: 1px solid #ddd; border-radius: 5px; padding: 10px; }
        .file-item { padding: 8px; border-bottom: 1px solid #eee; cursor: pointer; }
        .file-item:hover { background: #f8f9fa; }
        .file-item:last-child { border-bottom: none; }
        .btn-small { padding: 8px 15px; font-size: 14px; background: #6c757d; color: white; border: none; border-radius: 5px; cursor: pointer; }
        .btn-small:hover { background: #5a6268; }
        .btn-warning { background: #ffc107; color: #000; }
        .btn-warning:hover { background: #e0a800; }
    </style>
</head>
<body>
    <div class='container'>
        <div class='header'>
            <h1>SQLVault Decryption Portal</h1>
            <p>Decrypt encrypted SQL Server backups (Supports up to 4TB+ files)</p>
        </div>
        
        <div class='tab-container'>
            <div class='tab-buttons'>
                <button class='tab-button active' onclick=""showTab('small')"">Small Files (&lt;2GB)</button>
                <button class='tab-button' onclick=""showTab('large')"">Large Files (2GB-4TB+)</button>
                <button class='tab-button' onclick=""showTab('list')"">Available Backups</button>
            </div>
            
            <!-- Small Files Tab -->
            <div class='tab-content'>
                <div id='tab-small' class='tab-pane active'>
                    <form id='decryptFormSmall' enctype='multipart/form-data'>
                        <div class='form-group'>
                            <label for='encryptedFileSmall'>Encrypted Backup File:</label>
                            <input type='file' id='encryptedFileSmall' name='encryptedFile' accept='.encrypted' required>
                            <div class='key-id-example'>For files smaller than 2GB</div>
                        </div>
                        
                        <div class='form-group'>
                            <label for='encryptionKeySmall'>Encryption Key:</label>
                            <input type='text' id='encryptionKeySmall' name='encryptionKey' placeholder='Paste the encryption key from backup logs' required>
                            <div class='key-id-example'>Copy the encryption key shown in the backup operation logs</div>
                        </div>
                        
                        <button type='submit'> Decrypt Backup</button>
                    </form>
                </div>
                
                <!-- Large Files Tab -->
                <div id='tab-large' class='tab-pane'>
                    <form id='decryptFormLarge'>
                        <div class='form-group'>
                            <label for='filePath'>Encrypted Backup File Path:</label>
                            <input type='text' id='filePath' name='filePath' placeholder='C:\SQLVaultStorage\backups\your_backup.encrypted' required>
                            <div class='key-id-example'>Enter the full server path to the encrypted backup file</div>
                            <button type='button' class='btn-small' onclick='checkFilePath()'>Check File</button>
                        </div>
                        
                        <div class='form-group'>
                            <label for='encryptionKeyLarge'>Encryption Key:</label>
                            <input type='text' id='encryptionKeyLarge' name='encryptionKey' placeholder='Paste the encryption key from backup logs' required>
                            <div class='key-id-example'>Copy the encryption key shown in the backup operation logs</div>
                        </div>
                        
                        <div class='progress-container' id='progressContainer' style='display: none;'>
                            <div class='progress-bar'>
                                <div class='progress-fill' id='progressFill'></div>
                            </div>
                            <div class='progress-text' id='progressText'></div>
                        </div>
                        
                        <button type='submit' id='decryptLargeBtn'> Decrypt Large Backup</button>
                        <button type='button' class='btn-warning' onclick='startChunkedDecryption()' id='chunkedBtn' style='display: none;'> Start Chunked Decryption</button>
                    </form>
                </div>
                
                <!-- Backup List Tab -->
                <div id='tab-list' class='tab-pane'>
                    <div class='form-group'>
                        <button type='button' class='btn-small' onclick='loadBackupList()'>Refresh Backup List</button>
                    </div>
                    <div id='backupList' class='file-list'>
                        <div class='info'>Click Refresh to load available backups</div>
                    </div>
                </div>
            </div>
        </div>
        
        <div id='result'></div>
        
        <div class='info' style='margin-top: 30px; padding: 15px;'>
            <h3>How to Use:</h3>
            <h4>For Small Files (&lt;2GB):</h4>
            <ol>
                <li>Take a backup using SQLVault Agent</li>
                <li>Copy the <strong>Encryption Key</strong> shown in the backup logs</li>
                <li>Upload the encrypted backup file (.encrypted)</li>
                <li>Paste the Encryption Key</li>
                <li>Click Decrypt - file will download automatically</li>
            </ol>
            
            <h4>For Large Files (2GB-4TB+):</h4>
            <ol>
                <li>Take a backup using SQLVault Agent</li>
                <li>Copy the <strong>Encryption Key</strong> shown in the backup logs</li>
                <li>Enter the server file path (e.g., C:\SQLVaultStorage\backups\...)</li>
                <li>Paste the Encryption Key</li>
                <li>Click ""Check File"" to verify</li>
                <li>Click ""Decrypt Large Backup"" or ""Start Chunked Decryption"" for very large files</li>
            </ol>
            <p><strong>Note:</strong> Each backup has a unique key. Keys cannot be reused.</p>
        </div>
    </div>
    
    <script>
        // Tab switching
        function showTab(tabName) {
            // Update buttons
            document.querySelectorAll('.tab-button').forEach(btn => {
                btn.classList.remove('active');
            });
            event.target.classList.add('active');
            
            // Update content
            document.querySelectorAll('.tab-pane').forEach(pane => {
                pane.classList.remove('active');
            });
            document.getElementById('tab-' + tabName).classList.add('active');
        }
        
        // Small file decryption
        document.getElementById('decryptFormSmall').addEventListener('submit', async function(e) {
            e.preventDefault();
            
            const formData = new FormData();
            formData.append('EncryptedFile', document.getElementById('encryptedFileSmall').files[0]);
            formData.append('EncryptionKey', document.getElementById('encryptionKeySmall').value);
            
            const resultDiv = document.getElementById('result');
            resultDiv.innerHTML = '<div class=""info""> Decrypting... Please wait.</div>';
            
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
                    
                    resultDiv.innerHTML = '<div class=""success""> Backup decrypted successfully! Download started.</div>';
                } else {
                    const error = await response.json();
                    resultDiv.innerHTML = '<div class=""error""> ' + error.error + '</div>';
                }
            } catch (error) {
                resultDiv.innerHTML = '<div class=""error""> Network error: ' + error.message + '</div>';
            }
        });
        
        // Large file decryption
        document.getElementById('decryptFormLarge').addEventListener('submit', async function(e) {
            e.preventDefault();
            await decryptLargeFile();
        });
        
        // Check file path
        async function checkFilePath() {
            const filePath = document.getElementById('filePath').value;
            const resultDiv = document.getElementById('result');
            
            if (!filePath) {
                resultDiv.innerHTML = '<div class=""error""> Please enter a file path.</div>';
                return;
            }
            
            resultDiv.innerHTML = '<div class=""info""> Checking file... Please wait.</div>';
            
            try {
                const response = await fetch('/api/decrypt/check-file', {
                    method: 'POST',
                    headers: { 'Content-Type': 'application/json' },
                    body: JSON.stringify({ filePath: filePath })
                });
                
                const result = await response.json();
                
                if (response.ok) {
                    if (result.exists) {
                        let html = '<div class=""success""> File found!</div>';
                        html += '<div class=""info"">';
                        html += '<strong>File Details:</strong><br>';
                        html += 'Size: ' + result.sizeGB + 'GB (' + result.sizeMB + 'MB)<br>';
                        html += 'Last Modified: ' + new Date(result.lastModified).toLocaleString();
                        
                        if (result.requiresChunked) {
                            html += '<br><strong> Large file detected. Use chunked decryption.</strong>';
                            document.getElementById('chunkedBtn').style.display = 'inline-block';
                            document.getElementById('decryptLargeBtn').style.display = 'none';
                        } else {
                            document.getElementById('chunkedBtn').style.display = 'none';
                            document.getElementById('decryptLargeBtn').style.display = 'inline-block';
                        }
                        
                        html += '</div>';
                        resultDiv.innerHTML = html;
                    } else {
                        resultDiv.innerHTML = '<div class=""error""> File not found. Please check the path.</div>';
                    }
                } else {
                    resultDiv.innerHTML = '<div class=""error""> ' + result.error + '</div>';
                }
            } catch (error) {
                resultDiv.innerHTML = '<div class=""error""> Network error: ' + error.message + '</div>';
            }
        }
        
        // Decrypt large file
        async function decryptLargeFile() {
            const filePath = document.getElementById('filePath').value;
            const encryptionKey = document.getElementById('encryptionKeyLarge').value;
            const resultDiv = document.getElementById('result');
            
            if (!filePath || !encryptionKey) {
                resultDiv.innerHTML = '<div class=""error""> File path and encryption key are required.</div>';
                return;
            }
            
            resultDiv.innerHTML = '<div class=""info""> Starting decryption... Please wait.</div>';
            
            try {
                const response = await fetch('/api/decrypt/decrypt-server-path', {
                    method: 'POST',
                    headers: { 'Content-Type': 'application/json' },
                    body: JSON.stringify({ 
                        filePath: filePath, 
                        encryptionKey: encryptionKey 
                    })
                });
                
                const result = await response.json();
                
                if (response.ok) {
                    if (result.requiresChunked) {
                        resultDiv.innerHTML = '<div class=""warning""> ' + result.message + '</div>';
                        document.getElementById('chunkedBtn').style.display = 'inline-block';
                    } else {
                        resultDiv.innerHTML = '<div class=""success""> ' + result.message + '</div>';
                        console.log('Decrypted file path:', result.decryptedPath);
                    }
                } else {
                    resultDiv.innerHTML = '<div class=""error""> ' + result.error + '</div>';
                }
            } catch (error) {
                resultDiv.innerHTML = '<div class=""error""> Network error: ' + error.message + '</div>';
            }
        }
        
        // Start chunked decryption
        async function startChunkedDecryption() {
            const filePath = document.getElementById('filePath').value;
            const encryptionKey = document.getElementById('encryptionKeyLarge').value;
            const resultDiv = document.getElementById('result');
            
            resultDiv.innerHTML = '<div class=""info""> Starting chunked decryption... This may take a while for large files.</div>';
            document.getElementById('progressContainer').style.display = 'block';
            
            try {
                const response = await fetch('/api/decrypt/decrypt-chunked', {
                    method: 'POST',
                    headers: { 'Content-Type': 'application/json' },
                    body: JSON.stringify({ 
                        filePath: filePath, 
                        encryptionKey: encryptionKey,
                        chunkSizeMB: 1024 // 1GB chunks
                    })
                });
                
                const result = await response.json();
                
                if (response.ok) {
                    resultDiv.innerHTML = '<div class=""success""> ' + result.message + '</div>';
                    console.log('Decrypted file path:', result.decryptedPath);
                } else {
                    resultDiv.innerHTML = '<div class=""error""> ' + result.error + '</div>';
                }
            } catch (error) {
                resultDiv.innerHTML = '<div class=""error""> Network error: ' + error.message + '</div>';
            } finally {
                document.getElementById('progressContainer').style.display = 'none';
            }
        }
        
        // Load backup list
        async function loadBackupList() {
            const backupListDiv = document.getElementById('backupList');
            backupListDiv.innerHTML = '<div class=""info"">⏳ Loading backup list...</div>';
            
            try {
                const response = await fetch('/api/decrypt/backup-list');
                const backups = await response.json();
                
                if (response.ok && Array.isArray(backups)) {
                    if (backups.length === 0) {
                        backupListDiv.innerHTML = '<div class=""info"">No backups found.</div>';
                        return;
                    }
                    
                    let html = '';
                    backups.forEach(backup => {
                        html += '<div class=""file-item"" onclick=""selectBackupPath(\'' + backup.localPath + '\')"">';
                        html += '<strong>' + backup.database + '</strong><br>';
                        html += 'File: ' + backup.fileName + '<br>';
                        html += 'Date: ' + backup.date + '<br>';
                        html += '<small>Click to select this path</small>';
                        html += '</div>';
                    });
                    backupListDiv.innerHTML = html;
                } else {
                    backupListDiv.innerHTML = '<div class=""error""> Failed to load backups.</div>';
                }
            } catch (error) {
                backupListDiv.innerHTML = '<div class=""error""> Network error: ' + error.message + '</div>';
            }
        }
        
        // Select backup path from list
        function selectBackupPath(path) {
            document.getElementById('filePath').value = path;
            showTab('large');
            checkFilePath();
        }
    </script>
</body>
</html>";

            return Content(html, "text/html");
        }
    }
}