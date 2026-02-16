# Wiris MathType - Quick Reference

## Configuration Switch

### Cloud SaaS (Current)
```xml
<add key="WirisMathTypeRenderUrl" value="https://www.wiris.net/demo/editor/render"/>
```

### Self-Hosted (After Installation)
```xml
<add key="WirisMathTypeRenderUrl" value="http://your-server/WirisMathType/editorservice.aspx/render"/>
```

**No code changes needed** - just update Web.config and restart application.

---

## Getting Self-Hosted Wiris

1. **Contact Wiris**: sales@wiris.com or https://www.wiris.com/en/contact/
2. **Request**: 
   - Wiris MathType Server Components for .NET
   - Product key/license
   - Font packages
   - Installation documentation

---

## Installation Summary

1. **Prerequisites**: IIS, ASP.NET 4.5+, Windows Server
2. **Install**: Extract to IIS application folder
3. **Configure**: Add product key to `web.config`
4. **Fonts**: Install provided font packages
5. **Test**: Verify endpoint works
6. **Update**: Change `WirisMathTypeRenderUrl` in your app's Web.config

---

## Testing

**Test endpoint directly**:
```bash
POST http://your-server/WirisMathType/editorservice.aspx/render
Content-Type: application/x-www-form-urlencoded

mml=<math xmlns="http://www.w3.org/1998/Math/MathML"><mi>x</mi></math>&format=png
```

**Expected**: PNG image bytes

---

## Documentation

- **Main Integration Guide**: `WIRIS_MATHTYPE_INTEGRATION.md`
- **Self-Hosted Installation**: `WIRIS_SELF_HOSTED_INSTALLATION_GUIDE.md`
- **Wiris Official Docs**: https://docs.wiris.com

---

## Support

- **Wiris Support**: support@wiris.com
- **Check Logs**: Application logs will show detailed error messages
- **Troubleshooting**: See installation guide for common issues
