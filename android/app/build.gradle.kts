plugins { id("com.android.application"); id("org.jetbrains.kotlin.android"); id("org.jetbrains.kotlin.plugin.compose") }

val appVersion = "1.5.0"
val appVersionCode = 10500
val keyFile = rootProject.file("keystore/release.jks")
val keyPassword1 = System.getenv("ANDROID_KEYSTORE_PASSWORD") ?: rootProject.file("keystore/password.txt").takeIf { it.exists() }?.readText()?.trim()

android {
    namespace = "com.polemarxos.omniarchiver"
    compileSdk = 36
    defaultConfig { applicationId = "com.polemarxos.omniarchiver"; minSdk = 29; targetSdk = 36; versionCode = appVersionCode; versionName = appVersion; ndk { abiFilters += listOf("arm64-v8a", "x86_64") } }
    signingConfigs { if (keyFile.exists() && keyPassword1 != null) create("release") { storeFile = keyFile; storePassword = keyPassword1; keyAlias = "omniarchiver"; keyPassword = keyPassword1 } }
    buildTypes { release { isMinifyEnabled = true; isShrinkResources = true; proguardFiles(getDefaultProguardFile("proguard-android-optimize.txt"), "proguard-rules.pro"); signingConfig = signingConfigs.findByName("release") } }
    buildFeatures { compose = true; buildConfig = true }
    compileOptions { sourceCompatibility = JavaVersion.VERSION_17; targetCompatibility = JavaVersion.VERSION_17 }
    kotlinOptions { jvmTarget = "17" }
    // the helper programs must lie on the disk as files, otherwise Android can't start them
    packaging { jniLibs { useLegacyPackaging = true; keepDebugSymbols += "**/*.so" }; resources { excludes += "META-INF/**" } }
    testOptions { unitTests { isIncludeAndroidResources = true; all { it.maxHeapSize = "2g"; it.setForkEvery(1); System.getenv("ROBOLECTRIC_REPO")?.let { u -> it.systemProperty("robolectric.dependency.repo.url", u) }; it.systemProperty("tools", System.getenv("OMNI_TOOLS") ?: ""); it.systemProperty("shots", System.getenv("SHOTS") ?: ""); it.testLogging { exceptionFormat = org.gradle.api.tasks.testing.logging.TestExceptionFormat.FULL; events("failed", "passed", "standard_out") } } } }
    lint { abortOnError = true; disable += listOf("GradleDependency", "AndroidGradlePluginVersion", "NewerVersionAvailable", "ScopedStorage", "AllFilesAccessPolicy", "OldTargetApi") }
}

dependencies {
    implementation(platform("androidx.compose:compose-bom:2025.05.01"))
    implementation("androidx.compose.material3:material3")
    implementation("androidx.compose.ui:ui")
    implementation("androidx.activity:activity-compose:1.10.1")
    implementation("androidx.core:core-ktx:1.16.0")
    implementation("org.brotli:dec:0.1.2")
    implementation("androidx.compose.material:material-icons-extended:1.7.8")
    testImplementation("junit:junit:4.13.2")
    testImplementation("org.robolectric:robolectric:4.14.1")
    testImplementation("androidx.compose.ui:ui-test-junit4")
    testImplementation("androidx.test:core-ktx:1.6.1")
    debugImplementation("androidx.compose.ui:ui-test-manifest")
}
