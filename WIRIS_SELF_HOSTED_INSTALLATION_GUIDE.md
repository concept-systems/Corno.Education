# Wiris MathType Self-Hosted Installation Guide

## Overview
This guide will help you install and configure Wiris MathType server components on your own server (self-hosted) instead of using the cloud SaaS. This is useful when your production server cannot reach Wiris cloud over HTTPS.

---

## Step 1: Obtain Wiris Server Components

### Where to Get It

1. **Contact Wiris Sales/Support**
   - **Website**: https://www.wiris.com/en/contact/
   - **Email**: sales@wiris.com or support@wiris.com
   - **Phone**: Check their website for regional contact numbers

2. **What to Request**
   - **Wiris MathType Server Components for .NET** (ASP.NET version)
   - **License/Product Key** for self-hosted deployment
   - **Font packages** required for rendering
   - **Installation documentation** specific to .NET/IIS
   - **API documentation** for the render service

3. **Licensing Requirements**
   - Self-hosted deployment requires a **separate license** from cloud SaaS
   - You'll need a **product key** that will be validated during installation
   - Pricing varies based on usage and deployment type

### Alternative: Check Existing License
- If you already have a Wiris license, check if it includes self-hosted rights
- Contact your Wiris account representative to upgrade if needed

---

## Step 2: Prerequisites

### Server Requirements

1. **Operating System**
   - Windows Server (2012 R2 or later recommended)
   - Or Windows 10/11 for development/testing

2. **IIS (Internet Information Services)**
   - IIS 7.0 or later
   - ASP.NET 4.5 or later enabled
   - Application Pool configured with appropriate .NET Framework version

3. **.NET Framework**
   - .NET Framework 4.5 or later (check Wiris documentation for exact version)
   - ASP.NET MVC support (if required by Wiris components)

4. **Disk Space**
   - Minimum 500 MB for installation
   - Additional space for cache and temporary files

5. **Permissions**
   - Write permissions for cache/temp folders
   - IIS application pool identity needs appropriate permissions

### Software to Install

1. **IIS Features** (if not already installed):
   ```
   - IIS Web Server
   - ASP.NET 4.5+
   - .NET Extensibility
   - ISAPI Extensions
   - ISAPI Filters
   ```

2. **Fonts** (provided by Wiris):
   - Wiris will provide font packages
   - Install fonts on the server where rendering occurs

---

## Step 3: Installation Process

### Option A: Install as Separate IIS Application (Recommended)

1. **Create IIS Application**
   - Open IIS Manager
   - Right-click on your website or create a new site
   - Create a new Application (e.g., `/WirisMathType`)
   - Set physical path to where you'll extract Wiris files

2. **Extract Wiris Server Components**
   - Extract the downloaded Wiris package to the application folder
   - Typical structure:
     ```
     C:\inetpub\wwwroot\WirisMathType\
     ├── bin\
     ├── Content\
     ├── editorservice.aspx
     ├── web.config
     └── ...
     ```

3. **Configure Application Pool**
   - Create or assign an Application Pool
   - Set .NET Framework version (4.0 or later)
   - Set Managed Pipeline Mode: **Integrated**
   - Set Identity (ApplicationPoolIdentity or specific user)

4. **Set Permissions**
   - Grant IIS_IUSRS read/execute permissions on the application folder
   - Grant write permissions on cache/temp folders (if specified by Wiris)

### Option B: Install Within Your Existing Application

1. **Extract to Subfolder**
   - Extract Wiris components to a subfolder in your existing application
   - Example: `C:\inetpub\wwwroot\YourApp\WirisMathType\`

2. **Configure as Virtual Directory**
   - In IIS, add as Virtual Directory under your main application
   - Set appropriate permissions

---

## Step 4: Configuration

### 1. Configure License/Product Key

Edit `web.config` in the Wiris application folder:

```xml
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <appSettings>
    <!-- Your Wiris product key (provided by Wiris) -->
    <add key="WirisProductKey" value="YOUR-PRODUCT-KEY-HERE" />
    
    <!-- Optional: Cache settings -->
    <add key="CacheEnabled" value="true" />
    <add key="CachePath" value="C:\Temp\WirisCache" />
  </appSettings>
  
  <system.web>
    <!-- Your ASP.NET configuration -->
  </system.web>
</configuration>
```

**Important**: 
- Replace `YOUR-PRODUCT-KEY-HERE` with the actual product key from Wiris
- The product key is validated on application startup
- Invalid keys will prevent the service from working

### 2. Install Required Fonts

1. **Locate Font Package**
   - Wiris provides font packages (usually in the download or separate file)
   - Fonts are required for proper equation rendering

2. **Install Fonts**
   - Copy font files (.ttf or .otf) to `C:\Windows\Fonts\`
   - Or install via Font Settings in Windows
   - Restart IIS after installing fonts

3. **Verify Font Installation**
   - Check that fonts appear in Windows Font settings
   - Common Wiris fonts: MathType fonts, STIX fonts, etc.

### 3. Configure Cache/Temp Folders

1. **Create Folders**
   ```
   C:\Temp\WirisCache\
   C:\Temp\WirisTemp\
   ```

2. **Set Permissions**
   - Grant IIS application pool identity **Full Control** on these folders
   - Or use a specific service account with appropriate permissions

3. **Update web.config** (if Wiris supports it):
   ```xml
   <add key="CachePath" value="C:\Temp\WirisCache" />
   <add key="TempPath" value="C:\Temp\WirisTemp" />
   ```

### 4. Configure CORS (if needed)

If your main application is on a different domain/port, add CORS headers in `web.config`:

```xml
<system.webServer>
  <httpProtocol>
    <customHeaders>
      <add name="Access-Control-Allow-Origin" value="*" />
      <add name="Access-Control-Allow-Methods" value="GET, POST, OPTIONS" />
      <add name="Access-Control-Allow-Headers" value="Content-Type" />
    </customHeaders>
  </httpProtocol>
</system.webServer>
```

**Security Note**: Use specific origins instead of `*` in production.

---

## Step 5: Update Your Application Configuration

### Update Web.config in Your Main Application

Edit `Presentation\Corno.Education\Web.config`:

```xml
<appSettings>
  <!-- Change from cloud to self-hosted endpoint -->
  <!-- OLD: <add key="WirisMathTypeRenderUrl" value="https://www.wiris.net/demo/editor/render"/> -->
  
  <!-- NEW: Self-hosted endpoint -->
  <add key="WirisMathTypeRenderUrl" value="http://your-server/WirisMathType/editorservice.aspx/render"/>
  
  <!-- Or if on same server, use localhost or relative path -->
  <!-- <add key="WirisMathTypeRenderUrl" value="http://localhost/WirisMathType/editorservice.aspx/render"/> -->
</appSettings>
```

**Endpoint Format**:
- **Render endpoint**: `http://your-server/WirisMathType/editorservice.aspx/render`
- **Alternative**: Check Wiris documentation for exact endpoint format
- May vary: `/render`, `/api/render`, `/editorservice.aspx/render`, etc.

### Determine Correct Endpoint

1. **Check Wiris Documentation** provided with the download
2. **Test Common Endpoints**:
   - `http://your-server/WirisMathType/editorservice.aspx/render`
   - `http://your-server/WirisMathType/render`
   - `http://your-server/WirisMathType/api/render`
   - `http://your-server/WirisMathType/Hand/render`

---

## Step 6: Testing

### 1. Test Wiris Service Directly

**Using Browser**:
1. Navigate to: `http://your-server/WirisMathType/test.html` (if provided)
2. Or: `http://your-server/WirisMathType/` (should show Wiris info page)

**Using curl/Postman**:
```bash
POST http://your-server/WirisMathType/editorservice.aspx/render
Content-Type: application/x-www-form-urlencoded

mml=<math xmlns="http://www.w3.org/1998/Math/MathML"><mi>x</mi><mo>=</mo><mn>2</mn></math>&format=png
```

**Expected Response**: PNG image bytes

### 2. Test from Your Application

1. **Check Logs**:
   - Look for log entries when `RenderMathMlToPng` is called
   - Should show: "Attempting to render MathML using endpoint: http://your-server/..."

2. **Test with Sample Data**:
   - Use your test MathML: `<math xmlns="http://www.w3.org/1998/Math/MathML"><mroot><mn>3</mn><mn>1</mn></mroot></math>`
   - Generate a PDF and verify equations appear as images

3. **Verify Image Generation**:
   - Check that `<math>` tags are replaced with `<img>` tags
   - Images should be base64-encoded PNG data

### 3. Common Issues and Solutions

**Issue**: 404 Not Found
- **Solution**: Verify endpoint URL is correct
- Check IIS application path and virtual directory configuration

**Issue**: 500 Internal Server Error
- **Solution**: Check IIS logs (`C:\inetpub\logs\LogFiles\`)
- Verify product key is correct in web.config
- Check font installation
- Verify folder permissions

**Issue**: Empty Response
- **Solution**: Check Wiris application logs
- Verify MathML format is correct
- Test with simple MathML first: `<math><mi>x</mi></math>`

**Issue**: CORS Errors
- **Solution**: Add CORS headers in Wiris web.config (see Step 4.4)

---

## Step 7: Production Deployment

### 1. Security Considerations

- **Use HTTPS**: Configure SSL certificate for the Wiris endpoint
- **Restrict Access**: Use firewall rules to limit access to internal network only
- **Authentication**: Consider adding authentication if Wiris supports it
- **CORS**: Use specific origins, not `*`

### 2. Performance Optimization

- **Enable Caching**: Configure cache settings in Wiris web.config
- **Application Pool**: Use dedicated application pool with appropriate memory limits
- **Load Balancing**: If using multiple servers, configure load balancing

### 3. Monitoring

- **IIS Logs**: Monitor for errors
- **Application Logs**: Check Wiris-specific logs (if available)
- **Performance**: Monitor CPU and memory usage
- **Cache**: Monitor cache folder size

---

## Step 8: Troubleshooting

### Check IIS Logs
```
Location: C:\inetpub\logs\LogFiles\W3SVC{site-id}\
Look for: HTTP status codes, request URLs, errors
```

### Check Application Event Log
```
Windows Event Viewer → Application Log
Look for: .NET errors, IIS errors, Wiris-specific errors
```

### Verify Configuration
1. **Product Key**: Ensure it's correct and valid
2. **Fonts**: Verify all required fonts are installed
3. **Permissions**: Check folder and file permissions
4. **Endpoint**: Verify endpoint URL matches actual service path

### Test Endpoint Manually
Use Postman or curl to test the endpoint directly:
```bash
curl -X POST "http://your-server/WirisMathType/editorservice.aspx/render" \
  -H "Content-Type: application/x-www-form-urlencoded" \
  -d "mml=<math xmlns='http://www.w3.org/1998/Math/MathML'><mi>x</mi></math>&format=png" \
  --output test.png
```

---

## Step 9: Switching Between Cloud and Self-Hosted

### Easy Configuration Switch

Your code already supports switching via configuration. Simply update `Web.config`:

**For Cloud SaaS**:
```xml
<add key="WirisMathTypeRenderUrl" value="https://www.wiris.net/demo/editor/render"/>
```

**For Self-Hosted**:
```xml
<add key="WirisMathTypeRenderUrl" value="http://your-server/WirisMathType/editorservice.aspx/render"/>
```

**No code changes needed!** Just restart the application.

---

## Step 10: Support and Resources

### Wiris Resources
- **Documentation**: https://docs.wiris.com
- **Support Portal**: Check your Wiris account for support access
- **Community**: Wiris forums (if available)

### Getting Help
1. **Wiris Support**: Contact support@wiris.com with:
   - Your license/product key
   - Error messages
   - Server configuration details
   - IIS version and .NET Framework version

2. **Check Logs**: Always check IIS and application logs first

3. **Test Simple Cases**: Start with simple MathML before testing complex equations

---

## Summary Checklist

- [ ] Contacted Wiris for server components and license
- [ ] Received Wiris .NET server components package
- [ ] Received product key/license
- [ ] Received font packages
- [ ] Installed IIS and ASP.NET prerequisites
- [ ] Created IIS application for Wiris
- [ ] Extracted Wiris files to application folder
- [ ] Configured product key in web.config
- [ ] Installed required fonts
- [ ] Created and configured cache/temp folders
- [ ] Set appropriate permissions
- [ ] Updated main application Web.config with self-hosted endpoint
- [ ] Tested Wiris service directly (browser/curl)
- [ ] Tested from your application
- [ ] Verified equations render correctly in PDF
- [ ] Configured security (HTTPS, CORS, etc.)
- [ ] Set up monitoring and logging

---

## Next Steps

After installation:
1. Test with your actual MathML data
2. Monitor performance and errors
3. Optimize cache settings if needed
4. Document your specific configuration for future reference
5. Set up backup/restore procedures for the Wiris application

---

## Important Notes

- **License**: Self-hosted requires a separate license from cloud SaaS
- **Updates**: Keep Wiris components updated for security and features
- **Backup**: Include Wiris configuration in your backup strategy
- **Documentation**: Keep Wiris documentation and your configuration notes

If you encounter issues during installation, check the troubleshooting section or contact Wiris support with specific error messages and configuration details.
