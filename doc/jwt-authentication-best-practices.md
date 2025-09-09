# JWT Authentication Best Practices

## Authorization Header 實務問題與解決方案

### 🚨 問題發現

如果使用Authorization Header方式，確實**每個需要認證的AJAX請求都要手動加上header**，這會造成：

1. **大量重複代碼** - 每個$.ajax()都要寫headers
2. **維護困難** - 如果token格式改變，要修改很多地方
3. **容易遺漏** - 新的API call可能忘記加header

### 📝 範例問題代碼

```javascript
// 每個請求都要重複寫這些code
$.ajax({
    url: '/api/userinfo',
    method: 'GET',
    headers: {
        'Authorization': 'Bearer ' + localStorage.getItem('jwtToken')
    }
});

$.ajax({
    url: '/api/orders',
    method: 'POST',
    headers: {
        'Authorization': 'Bearer ' + localStorage.getItem('jwtToken')
    },
    data: orderData
});
```

## 💡 實務解決方案

### 1. 全域AJAX設定 (最推薦)

```javascript
// 在應用程式初始化時設定一次即可
$.ajaxSetup({
    beforeSend: function(xhr) {
        var token = localStorage.getItem('jwtToken');
        if (token) {
            xhr.setRequestHeader('Authorization', 'Bearer ' + token);
        }
    }
});

// 之後所有的AJAX請求都會自動加上Authorization header
$.get('/api/userinfo');
$.post('/api/orders', orderData);
```

**優點：**
- 設定一次，全站生效
- 不需要修改既有的AJAX代碼
- 自動處理token的添加

**注意事項：**
- 會影響所有AJAX請求，包括不需要認證的API
- 可能需要在某些請求中選擇性關閉

### 2. 自定義AJAX包裝函數

```javascript
function authenticatedAjax(options) {
    // 確保headers物件存在
    options.headers = options.headers || {};
    
    // 自動添加Authorization header
    var token = localStorage.getItem('jwtToken');
    if (token) {
        options.headers['Authorization'] = 'Bearer ' + token;
    }
    
    return $.ajax(options);
}

// 使用方式
authenticatedAjax({
    url: '/api/userinfo',
    method: 'GET'
});

authenticatedAjax({
    url: '/api/orders',
    method: 'POST',
    data: orderData
});
```

**優點：**
- 只影響需要認證的請求
- 可以在包裝函數中添加額外的邏輯（如錯誤處理）
- 更容易控制和測試

### 3. Axios Interceptors (如果使用Axios)

```javascript
// 請求攔截器
axios.interceptors.request.use(
    config => {
        const token = localStorage.getItem('jwtToken');
        if (token) {
            config.headers.Authorization = `Bearer ${token}`;
        }
        return config;
    },
    error => {
        return Promise.reject(error);
    }
);

// 響應攔截器 (可選，處理token過期等情況)
axios.interceptors.response.use(
    response => response,
    error => {
        if (error.response?.status === 401) {
            // Token過期或無效，重導向到登入頁面
            localStorage.removeItem('jwtToken');
            window.location.href = '/Login';
        }
        return Promise.reject(error);
    }
);
```

**優點：**
- 自動處理請求和響應
- 可以統一處理認證錯誤
- 更現代的API設計

### 4. 混合方式：選擇性應用

```javascript
// 全域設定，但允許覆蓋
$.ajaxSetup({
    beforeSend: function(xhr, settings) {
        // 檢查是否有特殊標記不需要認證
        if (!settings.skipAuth) {
            var token = localStorage.getItem('jwtToken');
            if (token) {
                xhr.setRequestHeader('Authorization', 'Bearer ' + token);
            }
        }
    }
});

// 不需要認證的請求
$.ajax({
    url: '/api/public-data',
    skipAuth: true
});

// 需要認證的請求 (自動加header)
$.get('/api/user-data');
```

## 🔐 安全考量

### Token存放位置比較

| 方式 | 安全性 | XSS風險 | CSRF風險 | 實作複雜度 |
|------|--------|---------|----------|------------|
| localStorage | 中等 | 高 | 低 | 低 |
| sessionStorage | 中等 | 高 | 低 | 低 |
| HttpOnly Cookie | 高 | 低 | 高 | 中 |
| Memory (變數) | 高 | 中 | 低 | 高 |

### 推薦做法

1. **開發環境：** localStorage + Authorization Header
2. **生產環境：** HttpOnly Cookie + CSRF Token
3. **高安全需求：** Memory storage + 短期token + Refresh token

## 📚 延伸閱讀

- [OWASP JWT Security Cheat Sheet](https://cheatsheetseries.owasp.org/cheatsheets/JSON_Web_Token_for_Java_Cheat_Sheet.html)
- [RFC 6750 - The OAuth 2.0 Authorization Framework: Bearer Token Usage](https://tools.ietf.org/html/rfc6750)
- [MDN - Using HTTP cookies](https://developer.mozilla.org/en-US/docs/Web/HTTP/Cookies)

---

*最後更新：2025-09-09*
*專案：JWT_MVC5*