# called by name from libomni.so
-keep class com.polemarxos.omniarchiver.core.OmniEngine { native <methods>; }
-keepnames class com.polemarxos.omniarchiver.core.OmniEngine
-dontwarn org.brotli.**
