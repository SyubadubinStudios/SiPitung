/*
 * Si Pitung: Legends of Batavia — Android native bridge
 * Created by Ariana Mischa Fadhila from Syubadubin Studios
 *
 * raylib's PLATFORM_ANDROID backend runs inside a NativeActivity: the native_app_glue spawns a
 * dedicated thread that calls android_main(), which then calls a C `main()`. This shim supplies
 * that `main()` and forwards it to the managed (.NET for Android) game entry point, which
 * MainActivity registers through SiPitung_RegisterMain() before the native activity starts.
 */
#include <android/log.h>
#include <android_native_app_glue.h>
#include <jni.h>
#include <stddef.h>
#include <unistd.h>

#define SIPITUNG_EXPORT __attribute__((visibility("default")))
#define LOG_TAG "SiPitung"

typedef int (*sipitung_main_fn)(void);

// Provided by raylib's rcore_android.c
struct android_app *GetAndroidApp(void);

static volatile sipitung_main_fn g_managedMain = NULL;

SIPITUNG_EXPORT void SiPitung_RegisterMain(sipitung_main_fn fn)
{
    g_managedMain = fn;
}

int main(int argc, char *argv[])
{
    (void)argc;
    (void)argv;

    // MainActivity registers the callback before base.OnCreate(); still wait briefly to be robust
    // against any ordering differences between the Java and native activity start-up.
    for (int i = 0; (i < 1000) && (g_managedMain == NULL); i++) usleep(5000);

    if (g_managedMain == NULL)
    {
        __android_log_print(ANDROID_LOG_FATAL, LOG_TAG, "Managed game entry point was never registered.");
        return 1;
    }

    // The glue thread is a plain pthread: attach it to the JVM so managed code running on it can
    // use Android Java APIs (AssetManager, logging, locale...) through JNI.
    struct android_app *app = GetAndroidApp();
    JavaVM *vm = ((app != NULL) && (app->activity != NULL)) ? app->activity->vm : NULL;
    JNIEnv *env = NULL;
    int attached = 0;
    if (vm != NULL)
    {
        if ((*vm)->GetEnv(vm, (void **)&env, JNI_VERSION_1_6) == JNI_EDETACHED)
        {
            JavaVMAttachArgs args = { JNI_VERSION_1_6, "SiPitungGame", NULL };
            attached = ((*vm)->AttachCurrentThread(vm, &env, &args) == JNI_OK);
        }
    }

    __android_log_print(ANDROID_LOG_INFO, LOG_TAG, "Entering managed game loop on native activity thread (JVM attached: %d).", attached);
    int rc = g_managedMain();
    __android_log_print(ANDROID_LOG_INFO, LOG_TAG, "Managed game loop exited with code %d.", rc);

    if (attached) (*vm)->DetachCurrentThread(vm);
    return rc;
}
