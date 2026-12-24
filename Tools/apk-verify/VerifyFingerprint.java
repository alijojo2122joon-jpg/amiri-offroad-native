import com.android.apksig.ApkVerifier;
import java.io.File;
import java.security.MessageDigest;
import java.security.cert.X509Certificate;
import java.util.HexFormat;
class VerifyFingerprint {
 public static void main(String[] args) throws Exception {
   ApkVerifier.Result result=new ApkVerifier.Builder(new File(args[0])).build().verify();
   if(!result.isVerified())throw new IllegalArgumentException("APK signature verification failed: "+result.getErrors());
   for(X509Certificate cert:result.getSignerCertificates()){
     byte[] digest=MessageDigest.getInstance("SHA-256").digest(cert.getEncoded());
     System.out.println("sha256="+HexFormat.of().formatHex(digest));
   }
 }
}
