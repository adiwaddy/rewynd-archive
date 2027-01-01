namespace ReTilted.Launcher.Services;

public static class UpdateKey
{
	public const string PublicKey = "MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAE/4RUaf18XmFmst4JSPPv7syT7KuBnzWCSSuTbOTzRD+zZiH/QH4qo1c30oCCm4Vj+g661Fizaa80hwfxSiQm9g==";

	public static bool IsSet => "MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAE/4RUaf18XmFmst4JSPPv7syT7KuBnzWCSSuTbOTzRD+zZiH/QH4qo1c30oCCm4Vj+g661Fizaa80hwfxSiQm9g==".Length > 0;
}
