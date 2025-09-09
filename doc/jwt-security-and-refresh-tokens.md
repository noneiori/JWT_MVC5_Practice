# JWT Security & Refresh Token 實務指南

## 🔐 JWT安全性的常見誤解

### 核心問題：「JWT可以被修改，不需要擔心安全性嗎？」

這是一個很重要的安全觀察！無論是Cookie還是Header都可以被修改，但關鍵在於理解JWT的安全機制。

## JWT的安全原理

JWT的安全性**不依賴於傳輸方式**，而是依賴於**數位簽章驗證**：

### 1. 數位簽章驗證

```csharp
// 後端驗證token時會檢查簽章
var validationParameters = new TokenValidationParameters
{
    ValidateIssuerSigningKey = true,  // 驗證簽章
    IssuerSigningKey = new SymmetricSecurityKey(secretKey),
    ValidateIssuer = true,
    ValidateAudience = true,
    ValidateLifetime = true,
    ClockSkew = TimeSpan.Zero
};

var principal = tokenHandler.ValidateToken(token, validationParameters, out validatedToken);
```

### 2. 簽章無法偽造

- **JWT結構**: `Header.Payload.Signature`
- **簽章計算**: `HMACSHA256(Header + Payload, SecretKey)`
- **安全關鍵**: 沒有SecretKey就無法產生有效簽章

## 🚨 攻擊場景分析

### 場景1：修改token內容

```javascript
// 攻擊者嘗試修改用戶名
// 原始: eyJ0eXAiOiJKV1QiLCJhbGciOiJIUzI1NiJ9.eyJ1c2VyIjoiYWRtaW4ifQ.validSignature
// 修改: eyJ0eXAiOiJKV1QiLCJhbGciOiJIUzI1NiJ9.eyJ1c2VyIjoicm9vdCJ9.invalidSignature
```

**結果**: 簽章驗證失敗 → 後端拒絕請求 ❌

### 場景2：重放攻擊

```javascript
// 攻擊者截取並重複使用有效token
```

**結果**: 
- 如果token未過期 → 攻擊成功 ⚠️
- 如果token已過期 → 攻擊失敗 ✅

### 場景3：竊取token (XSS攻擊)

```javascript
// XSS攻擊竊取localStorage中的token
localStorage.getItem('jwtToken')
```

**結果**: 攻擊成功，可以冒充用戶 ⚠️

## 🛡️ 真正需要擔心的安全問題

### 1. Token洩漏（最大風險）
- **XSS攻擊** → localStorage暴露
- **中間人攻擊** → HTTP傳輸被截取
- **日誌記錄** → URL參數被記錄
- **瀏覽器開發工具** → 開發者可以看到localStorage

### 2. Token重放
- 攻擊者取得有效token並重複使用
- **解決方案**: 短期token + Refresh token

### 3. 缺少HTTPS
- Token在網路傳輸時被截取
- **解決方案**: 強制HTTPS

## 📊 Cookie vs Header 安全性比較

| 攻擊類型 | localStorage + Header | HttpOnly Cookie |
|----------|----------------------|-----------------|
| XSS竊取token | ❌ 高風險 | ✅ 安全（HttpOnly） |
| CSRF攻擊 | ✅ 安全 | ❌ 需要CSRF token |
| 中間人攻擊 | ⚠️ 需要HTTPS | ⚠️ 需要HTTPS |
| 重放攻擊 | ⚠️ 都有風險 | ⚠️ 都有風險 |
| 開發工具查看 | ❌ 可見 | ✅ 不可見 |

## 💡 實務安全建議

### 1. 多層防護

```csharp
// 短期token (15分鐘)
var tokenDescriptor = new SecurityTokenDescriptor
{
    Expires = DateTime.UtcNow.AddMinutes(15),
    ValidateLifetime = true,
    ValidateIssuer = true,
    ValidateAudience = true,
    // ...
};
```

### 2. 敏感操作額外驗證

```csharp
[JwtAuthorize]
[RequireRecentLogin] // 重要操作要求重新輸入密碼
public ActionResult DeleteAllData() 
{
    // 刪除重要資料前要求用戶重新輸入密碼
}
```

### 3. 安全標頭

```csharp
// 防XSS
Response.Headers.Add("X-Content-Type-Options", "nosniff");
Response.Headers.Add("X-XSS-Protection", "1; mode=block");

// 防CSRF (如使用Cookie)
[ValidateAntiForgeryToken]
public ActionResult SensitiveAction() { }
```

---

# 🔄 Refresh Token 機制詳解

## 雙Token策略原理

### Token類型
- **Access Token** - 短期（15-30分鐘），用於API存取
- **Refresh Token** - 長期（7-30天），用於換發新的Access Token

### 安全優勢
1. **縮短暴露時間** - Access Token只有15分鐘生命週期
2. **可控撤銷** - 可隨時撤銷Refresh Token
3. **無感體驗** - 用戶不需要重複登入

## 📊 完整實作流程

### 1. 登入時發放雙Token

```csharp
public class TokenResponse 
{
    public string AccessToken { get; set; }    // 15分鐘
    public string RefreshToken { get; set; }   // 7天
    public DateTime AccessTokenExpires { get; set; }
}

[HttpPost]
public ActionResult Login(string username, string password)
{
    if (ValidateUser(username, password))
    {
        var accessToken = GenerateAccessToken(username);
        var refreshToken = GenerateRefreshToken(username);
        
        // 儲存Refresh Token到資料庫
        SaveRefreshTokenToDatabase(username, refreshToken);
        
        return Json(new TokenResponse {
            AccessToken = accessToken,
            RefreshToken = refreshToken,
            AccessTokenExpires = DateTime.UtcNow.AddMinutes(15)
        });
    }
    
    return Json(new { success = false });
}

private string GenerateRefreshToken(string username)
{
    var refreshTokenDescriptor = new SecurityTokenDescriptor
    {
        Subject = new ClaimsIdentity(new[] { new Claim("username", username) }),
        Expires = DateTime.UtcNow.AddDays(7),
        Issuer = _issuer,
        Audience = _audience,
        SigningCredentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.ASCII.GetBytes(_secretKey)),
            SecurityAlgorithms.HmacSha256Signature)
    };
    
    var tokenHandler = new JwtSecurityTokenHandler();
    var refreshToken = tokenHandler.CreateToken(refreshTokenDescriptor);
    return tokenHandler.WriteToken(refreshToken);
}
```

### 2. API請求使用Access Token

```javascript
// 正常API請求
$.ajax({
    url: '/api/userdata',
    headers: { 'Authorization': 'Bearer ' + accessToken },
    success: function(data) {
        // 處理成功回應
    },
    error: function(xhr) {
        if (xhr.status === 401) {
            // Access Token可能過期，嘗試refresh
            refreshAndRetry();
        }
    }
});
```

### 3. Access Token過期時自動換發

```javascript
// 全域AJAX錯誤處理
$.ajaxSetup({
    error: function(xhr, textStatus, errorThrown) {
        if (xhr.status === 401) {
            // Access Token過期，嘗試用Refresh Token換發
            refreshAccessToken().then(function(newToken) {
                // 重試原本的請求
                retryOriginalRequest(newToken);
            }).catch(function() {
                // Refresh也失敗，跳轉登入頁
                window.location.href = '/Login';
            });
        }
    }
});

function refreshAccessToken() {
    return new Promise(function(resolve, reject) {
        $.post('/auth/refresh', {
            refreshToken: localStorage.getItem('refreshToken')
        })
        .done(function(response) {
            if (response.success) {
                localStorage.setItem('accessToken', response.accessToken);
                localStorage.setItem('refreshToken', response.refreshToken);
                resolve(response.accessToken);
            } else {
                reject(response);
            }
        })
        .fail(function() {
            reject();
        });
    });
}
```

### 4. Refresh API端點

```csharp
[HttpPost]
public ActionResult Refresh(string refreshToken)
{
    try
    {
        // 1. 驗證Refresh Token格式
        if (string.IsNullOrEmpty(refreshToken))
        {
            return Json(new { success = false, message = "Refresh token required" });
        }
        
        // 2. 驗證Refresh Token簽章和過期時間
        var username = ValidateTokenAndGetUsername(refreshToken);
        
        // 3. 檢查資料庫中的Refresh Token（防止撤銷的token被使用）
        var storedToken = GetRefreshTokenFromDatabase(refreshToken);
        if (storedToken == null || storedToken.IsRevoked)
        {
            // 如果已撤銷的token被使用，可能是攻擊行為
            if (storedToken?.IsRevoked == true)
            {
                RevokeAllUserRefreshTokens(storedToken.Username);
                LogSuspiciousActivity(storedToken.Username, "Revoked refresh token reused");
            }
            
            return Json(new { success = false, message = "Invalid refresh token" });
        }
        
        // 4. 產生新的Access Token
        var newAccessToken = GenerateAccessToken(username);
        
        // 5. Token輪替：產生新的Refresh Token並撤銷舊的
        var newRefreshToken = GenerateRefreshToken(username);
        RevokeRefreshToken(refreshToken); // 撤銷舊的
        SaveRefreshTokenToDatabase(username, newRefreshToken); // 保存新的
        
        return Json(new {
            success = true,
            accessToken = newAccessToken,
            refreshToken = newRefreshToken,
            accessTokenExpires = DateTime.UtcNow.AddMinutes(15)
        });
    }
    catch (Exception ex)
    {
        System.Diagnostics.Debug.WriteLine($"Refresh token validation failed: {ex.Message}");
        return Json(new { success = false, message = "Invalid refresh token" });
    }
}
```

## 🗄️ 資料庫設計

### Refresh Token表格

```sql
CREATE TABLE RefreshTokens (
    Id INT IDENTITY(1,1) PRIMARY KEY,
    Token NVARCHAR(500) NOT NULL UNIQUE,
    Username NVARCHAR(100) NOT NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
    ExpiresAt DATETIME2 NOT NULL,
    IsRevoked BIT NOT NULL DEFAULT 0,
    RevokedAt DATETIME2 NULL,
    DeviceInfo NVARCHAR(200) NULL, -- 可選：裝置指紋
    IpAddress NVARCHAR(45) NULL,   -- 可選：IP位址
    INDEX IX_RefreshTokens_Username (Username),
    INDEX IX_RefreshTokens_Token (Token),
    INDEX IX_RefreshTokens_ExpiresAt (ExpiresAt)
);
```

### 資料庫操作

```csharp
public class RefreshToken
{
    public int Id { get; set; }
    public string Token { get; set; }
    public string Username { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime ExpiresAt { get; set; }
    public bool IsRevoked { get; set; }
    public DateTime? RevokedAt { get; set; }
    public string DeviceInfo { get; set; }
    public string IpAddress { get; set; }
}

private void SaveRefreshTokenToDatabase(string username, string token)
{
    using (var connection = new SqlConnection(connectionString))
    {
        var sql = @"INSERT INTO RefreshTokens (Token, Username, ExpiresAt, DeviceInfo, IpAddress) 
                    VALUES (@token, @username, @expiresAt, @deviceInfo, @ipAddress)";
        
        connection.Execute(sql, new {
            token = token,
            username = username,
            expiresAt = DateTime.UtcNow.AddDays(7),
            deviceInfo = GetDeviceInfo(Request),
            ipAddress = GetClientIpAddress(Request)
        });
    }
}

private RefreshToken GetRefreshTokenFromDatabase(string token)
{
    using (var connection = new SqlConnection(connectionString))
    {
        var sql = @"SELECT * FROM RefreshTokens 
                    WHERE Token = @token AND ExpiresAt > GETUTCDATE()";
        
        return connection.QueryFirstOrDefault<RefreshToken>(sql, new { token });
    }
}

private void RevokeRefreshToken(string token)
{
    using (var connection = new SqlConnection(connectionString))
    {
        var sql = @"UPDATE RefreshTokens 
                    SET IsRevoked = 1, RevokedAt = GETUTCDATE() 
                    WHERE Token = @token";
        
        connection.Execute(sql, new { token });
    }
}
```

## 💾 前端Token管理器

### 自動化Token管理類

```javascript
class TokenManager {
    constructor() {
        this.accessToken = localStorage.getItem('accessToken');
        this.refreshToken = localStorage.getItem('refreshToken');
        this.tokenExpiry = localStorage.getItem('tokenExpiry');
        this.isRefreshing = false;
        this.refreshPromise = null;
        this.failedQueue = [];
    }
    
    async makeAuthenticatedRequest(config) {
        // 檢查Access Token是否即將過期（提前2分鐘refresh）
        if (this.isTokenExpiringSoon()) {
            await this.refreshTokens();
        }
        
        return this.executeWithAuth(config);
    }
    
    async executeWithAuth(config) {
        config.headers = config.headers || {};
        config.headers['Authorization'] = `Bearer ${this.accessToken}`;
        
        try {
            return await $.ajax(config);
        } catch (error) {
            if (error.status === 401 && !this.isRefreshing) {
                return this.handleTokenRefresh(config);
            }
            throw error;
        }
    }
    
    async handleTokenRefresh(originalConfig) {
        if (this.isRefreshing) {
            // 如果正在refresh，將請求加入佇列
            return new Promise((resolve, reject) => {
                this.failedQueue.push({ resolve, reject, config: originalConfig });
            });
        }
        
        this.isRefreshing = true;
        
        try {
            await this.refreshTokens();
            this.processQueue(null);
            
            // 重新執行原始請求
            return this.executeWithAuth(originalConfig);
        } catch (error) {
            this.processQueue(error);
            this.logout();
            throw error;
        } finally {
            this.isRefreshing = false;
        }
    }
    
    async refreshTokens() {
        if (!this.refreshToken) {
            throw new Error('No refresh token available');
        }
        
        try {
            const response = await $.post('/auth/refresh', {
                refreshToken: this.refreshToken
            });
            
            if (response.success) {
                this.updateTokens(response);
            } else {
                throw new Error(response.message || 'Token refresh failed');
            }
        } catch (error) {
            this.clearTokens();
            throw error;
        }
    }
    
    updateTokens(response) {
        this.accessToken = response.accessToken;
        this.refreshToken = response.refreshToken;
        this.tokenExpiry = response.accessTokenExpires;
        
        localStorage.setItem('accessToken', this.accessToken);
        localStorage.setItem('refreshToken', this.refreshToken);
        localStorage.setItem('tokenExpiry', this.tokenExpiry);
    }
    
    isTokenExpiringSoon() {
        if (!this.tokenExpiry) return false;
        
        const expiryTime = new Date(this.tokenExpiry);
        const now = new Date();
        const twoMinutesFromNow = new Date(now.getTime() + 2 * 60 * 1000);
        
        return expiryTime <= twoMinutesFromNow;
    }
    
    processQueue(error) {
        this.failedQueue.forEach(({ resolve, reject, config }) => {
            if (error) {
                reject(error);
            } else {
                resolve(this.executeWithAuth(config));
            }
        });
        
        this.failedQueue = [];
    }
    
    clearTokens() {
        this.accessToken = null;
        this.refreshToken = null;
        this.tokenExpiry = null;
        
        localStorage.removeItem('accessToken');
        localStorage.removeItem('refreshToken');
        localStorage.removeItem('tokenExpiry');
    }
    
    logout() {
        if (this.refreshToken) {
            // 通知後端撤銷token
            $.post('/auth/logout', { refreshToken: this.refreshToken });
        }
        
        this.clearTokens();
        window.location.href = '/Login';
    }
}

// 全域使用
const tokenManager = new TokenManager();

// 取代所有的$.ajax調用
tokenManager.makeAuthenticatedRequest({
    url: '/api/userdata',
    method: 'GET'
}).then(function(data) {
    // 處理成功
}).catch(function(error) {
    // 處理錯誤
});
```

## 🎯 最佳實務總結

### 1. Token生命週期設計
- **Access Token**: 15-30分鐘（平衡安全性與用戶體驗）
- **Refresh Token**: 7-30天（根據應用敏感度調整）
- **敏感操作**: 要求重新認證（如更改密碼、刪除資料）

### 2. 儲存策略選擇
- **Access Token**: Memory > sessionStorage > localStorage
- **Refresh Token**: HttpOnly Cookie > localStorage（如果需要JS存取）

### 3. 安全機制
- **Token輪替**: 每次refresh產生新的Refresh Token
- **異常檢測**: 撤銷token被重複使用時撤銷所有該用戶的token
- **裝置管理**: 記錄裝置資訊，支援遠端登出
- **審計日誌**: 記錄所有token相關操作

### 4. 撤銷機制

```csharp
// 登出時撤銷token
[HttpPost]
public ActionResult Logout(string refreshToken)
{
    if (!string.IsNullOrEmpty(refreshToken))
    {
        RevokeRefreshToken(refreshToken);
    }
    return Json(new { success = true });
}

// 管理介面：撤銷特定裝置
[HttpPost]
public ActionResult RevokeDevice(int tokenId)
{
    var token = GetRefreshTokenById(tokenId);
    if (token != null && token.Username == User.Identity.Name)
    {
        RevokeRefreshToken(token.Token);
        return Json(new { success = true });
    }
    return Json(new { success = false });
}

// 緊急情況：撤銷用戶所有token
[HttpPost]
public ActionResult RevokeAllSessions()
{
    RevokeAllUserRefreshTokens(User.Identity.Name);
    return Json(new { success = true });
}
```

## 🔑 核心洞察

1. **JWT的安全性來自數位簽章，而不是傳輸方式的隱藏性**
2. **傳輸方式選擇主要影響便利性和特定攻擊的防護**
3. **Refresh Token機制是現代認證系統的標準配置**
4. **安全性是多層防護，沒有單一的完美解決方案**
5. **實務上要平衡安全性、用戶體驗和開發複雜度**

---

*最後更新：2025-09-09*  
*專案：JWT_MVC5*