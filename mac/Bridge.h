// Public Apple interfaces used by this target. On a Mac compile against the system SDK.
#pragma once
#ifndef CROSS_BUILD
#import <Cocoa/Cocoa.h>
#import <Carbon/Carbon.h>
#import <ScreenCaptureKit/ScreenCaptureKit.h>
#import <AVFoundation/AVFoundation.h>
#import <ServiceManagement/ServiceManagement.h>
#import <CommonCrypto/CommonDigest.h>
#import <QuartzCore/QuartzCore.h>
#else
#include <stdint.h>
#include <stddef.h>
#if __arm64__
typedef _Bool BOOL;
#else
typedef signed char BOOL;
#endif
typedef long NSInteger;
typedef unsigned long NSUInteger;
typedef struct { double x,y; } NSPoint;
typedef struct { double width,height; } NSSize;
typedef struct { NSPoint origin; NSSize size; } NSRect;
#define NSMakeRect(a,b,c,d) ((NSRect){{a,b},{c,d}})
#define YES ((BOOL)1)
#define NO ((BOOL)0)
#define nil ((id)0)
#define NSUTF8StringEncoding 4
#define NSApplicationActivationPolicyAccessory 1
#define NSWindowStyleMaskBorderless 0
#define NSBackingStoreBuffered 2
#define NSFloatingWindowLevel 3
#define NSControlStateValueOn 1
#define NSTextAlignmentCenter 1
#define NSImageScaleProportionallyUpOrDown 3
#define NSVisualEffectBlendingModeBehindWindow 0
#define NSVisualEffectMaterialHUDWindow 13
#define NSVisualEffectStateActive 1
#define NSWindowCollectionBehaviorCanJoinAllSpaces 1
#define NSWindowCollectionBehaviorFullScreenAuxiliary 256
#define NSModalResponseOK 1
#define NSApplicationTerminateCancel 0
#define NSApplicationTerminateNow 1
typedef NSUInteger NSApplicationTerminateReply;
typedef const void *CGColorRef;
typedef struct { int64_t value; int32_t timescale; uint32_t flags; int64_t epoch; } CMTime;
typedef void *CMSampleBufferRef;
typedef void *CMFormatDescriptionRef;
typedef void *CMBlockBufferRef;
typedef struct { double mSampleRate; uint32_t mFormatID,mFormatFlags,mBytesPerPacket,mFramesPerPacket,mBytesPerFrame,mChannelsPerFrame,mBitsPerChannel,mReserved; } AudioStreamBasicDescription;
typedef struct {uint32_t mNumberChannels,mDataByteSize;void *mData;} AudioBuffer;
typedef struct {uint32_t mNumberBuffers;AudioBuffer mBuffers[1];} AudioBufferList;
extern CMTime CMTimeMake(int64_t,int32_t);
extern double CMTimeGetSeconds(CMTime);
extern CMTime CMSampleBufferGetPresentationTimeStamp(CMSampleBufferRef);
extern CMFormatDescriptionRef CMSampleBufferGetFormatDescription(CMSampleBufferRef);
extern const AudioStreamBasicDescription *CMAudioFormatDescriptionGetStreamBasicDescription(CMFormatDescriptionRef);
extern long CMSampleBufferGetNumSamples(CMSampleBufferRef);
extern unsigned char CMSampleBufferDataIsReady(CMSampleBufferRef);
extern int32_t CMSampleBufferCopyPCMDataIntoAudioBufferList(CMSampleBufferRef,int32_t,int32_t,AudioBufferList*);
extern CMBlockBufferRef CMSampleBufferGetDataBuffer(CMSampleBufferRef);
extern size_t CMBlockBufferGetDataLength(CMBlockBufferRef);
extern int32_t CMBlockBufferCopyDataBytes(CMBlockBufferRef,size_t,size_t,void*);
extern const void *const kCFAllocatorNull;
extern int32_t CMAudioFormatDescriptionCreate(const void*,const AudioStreamBasicDescription*,size_t,const void*,size_t,const void*,const void*,CMFormatDescriptionRef*);
extern int32_t CMBlockBufferCreateWithMemoryBlock(const void*,void*,size_t,const void*,const void*,size_t,size_t,uint32_t,CMBlockBufferRef*);
extern int32_t CMAudioSampleBufferCreateReadyWithPacketDescriptions(const void*,CMBlockBufferRef,CMFormatDescriptionRef,long,CMTime,const void*,CMSampleBufferRef*);
extern void CFRelease(const void *);
extern unsigned char *CC_SHA256(const void*,uint32_t,unsigned char*);
typedef void (^ActionBlock)(void);
@class NSObject;
@protocol OS_dispatch_queue;
typedef NSObject<OS_dispatch_queue> *dispatch_queue_t;
extern struct dispatch_queue_s _dispatch_main_q;
#define dispatch_get_main_queue() ((__bridge dispatch_queue_t)(void *)&_dispatch_main_q)
extern dispatch_queue_t dispatch_queue_create(const char*,const void*) __attribute__((ns_returns_retained));
extern void dispatch_async(dispatch_queue_t,ActionBlock);
extern void dispatch_sync(dispatch_queue_t,ActionBlock);
extern dispatch_queue_t dispatch_get_global_queue(long,unsigned long);
@class NSString, NSData,NSArray,NSURL,NSDictionary,NSError,NSTimer, NSNotification;
@protocol NSObject @end
__attribute__((objc_root_class))
@interface NSObject <NSObject> { Class isa; }
+ (id)alloc;
+ (instancetype)new;
+ (Class)class;
- (BOOL)isKindOfClass:(Class)cls;
- (instancetype)init;
- (BOOL)respondsToSelector:(SEL)sel;
- (BOOL)isEqual:(id)obj;
@end
@interface NSString : NSObject
+ (instancetype)stringWithFormat:(NSString*)fmt,...;
+ (instancetype)stringWithUTF8String:(const char*)s;
@property(readonly)const char *UTF8String;
@property(readonly)const char *fileSystemRepresentation;
@property(readonly)NSUInteger length;
@property(readonly)NSString *lastPathComponent;
- (BOOL)isEqualToString:(NSString*)s;
- (BOOL)hasSuffix:(NSString*)s;
- (NSString*)stringByAppendingPathComponent:(NSString*)s;
- (NSString*)stringByAppendingString:(NSString*)s;
- (NSString*)substringToIndex:(NSUInteger)n;
- (NSString*)stringByDeletingLastPathComponent;
+ (instancetype)stringWithContentsOfFile:(NSString*)s encoding:(NSUInteger)encoding error:(NSError**)e;
- (BOOL)writeToFile:(NSString*)s atomically:(BOOL)a encoding:(NSUInteger)encoding error:(NSError**)e;
- (NSData*)dataUsingEncoding:(NSUInteger)enc;
@end
extern NSString *NSHomeDirectory(void);
extern NSString *NSTemporaryDirectory(void);
extern Class NSClassFromString(NSString*);
@interface NSMutableString : NSString
+ (instancetype)string;
- (void)appendFormat:(NSString*)s,...;
@end
@interface NSURL : NSObject
+ (instancetype)fileURLWithPath:(NSString*)p;
@property(readonly)NSString *path;
@end
@interface NSUUID:NSObject
+ (instancetype)UUID;
@property(readonly)NSString *UUIDString;
@end
@interface NSArray : NSObject
+ (instancetype)arrayWithObjects:(const id[])objects count:(NSUInteger)n;
@property(readonly)NSUInteger count;
@property(readonly)id firstObject;
- (id)objectAtIndexedSubscript:(NSUInteger)i;
- (NSArray*)sortedArrayUsingSelector:(SEL)s;
@end
@interface NSMutableArray:NSArray
+ (instancetype)array;
- (void)addObject:(id)s;
- (void)removeObjectAtIndex:(NSUInteger)i;
@end
@interface NSDictionary : NSObject
+ (instancetype)dictionaryWithObjects:(const id[])o forKeys:(const id[])keys count:(NSUInteger)n;
@end
@interface NSNumber:NSObject
+ (instancetype)numberWithInt:(int)n;
+ (instancetype)numberWithDouble:(double)n;
@end
@interface NSData : NSObject
+ (instancetype)dataWithContentsOfFile:(NSString*)file;
+ (instancetype)dataWithBytes:(const void *)ptr length:(NSUInteger)n;
@property(readonly)const void *bytes;
@property(readonly)NSUInteger length;
- (BOOL)writeToFile:(NSString*)file options:(NSUInteger)options error:(NSError**)err;
@end
@interface NSDate : NSObject
+ (instancetype)date;
@end
@interface NSDateFormatter : NSObject
@property(copy)NSString *dateFormat;
- (NSString*)stringFromDate:(NSDate*)d;
@end
@interface NSProcessInfo:NSObject
+ (instancetype)processInfo;
@property(readonly)double systemUptime;
@end
@interface NSFileManager:NSObject
+ (instancetype)defaultManager;
- (BOOL)createDirectoryAtPath:(NSString*)path withIntermediateDirectories:(BOOL)flag attributes:(NSDictionary*)attributes error:(NSError**)err;
- (BOOL)fileExistsAtPath:(NSString*)file;
- (NSArray*)contentsOfDirectoryAtPath:(NSString*)path error:(NSError**)e;
- (BOOL)copyItemAtPath:(NSString*)src toPath:(NSString*)dest error:(NSError**)e;
- (BOOL)trashItemAtURL:(NSURL*)url resultingItemURL:(NSURL**)result error:(NSError**)e;
- (BOOL)removeItemAtPath:(NSString*)file error:(NSError**)e;
@end
@interface NSRunningApplication:NSObject
+ (NSArray*)runningApplicationsWithBundleIdentifier:(NSString*)identifier;
@end
@interface NSBundle:NSObject
+ (instancetype)bundleWithPath:(NSString*)path;
@property(readonly)NSString *bundleIdentifier;
- (id)objectForInfoDictionaryKey:(NSString*)key;
+ (instancetype)mainBundle;
@property(readonly)NSString *resourcePath,*executablePath,*bundlePath;
@end
@interface NSUserDefaults:NSObject
+ (instancetype)standardUserDefaults;
- (NSString*)stringForKey:(NSString*)key;
- (void)setObject:(id)o forKey:(NSString*)key;
@end
@interface NSError:NSObject
@property(readonly)NSInteger code;
@property(readonly)NSString *localizedDescription;
@end
@interface NSTimer:NSObject
+ (instancetype)scheduledTimerWithTimeInterval:(double)t repeats:(BOOL)flag block:(void(^)(NSTimer*))block;
- (void)invalidate;
@end
@interface NSNotification:NSObject @end
@interface NSTask:NSObject
@property(copy)NSURL *executableURL,*currentDirectoryURL;
@property(copy)NSArray *arguments;
@property(readonly)int terminationStatus;
@property(readonly,getter=isRunning)BOOL running;
- (void)waitUntilExit;
- (void)terminate;
@property(copy)void (^terminationHandler)(NSTask*);
- (BOOL)launchAndReturnError:(NSError**)e;
@end
@interface CALayer:NSObject
@property double cornerRadius,borderWidth;
@property BOOL masksToBounds;
@property CGColorRef backgroundColor,borderColor;
@end
@interface NSColor:NSObject
- (void)setFill;
+ (instancetype)clearColor;
+ (instancetype)whiteColor;
+ (instancetype)labelColor;
+ (instancetype)secondaryLabelColor;
+ (instancetype)colorWithSRGBRed:(double)r green:(double)g blue:(double)b alpha:(double)a;
@property(readonly)CGColorRef CGColor;
@end
@interface NSFont:NSObject
+ (instancetype)systemFontOfSize:(double)size weight:(double)weight;
+ (instancetype)monospacedDigitSystemFontOfSize:(double)size weight:(double)weight;
@end
@class NSImage,NSWindow;
@interface NSBezierPath:NSObject
+ (instancetype)bezierPathWithRoundedRect:(NSRect)rect xRadius:(double)x yRadius:(double)y;
- (void)fill;
@end
@interface NSView:NSObject
@property(readonly)NSWindow *window;
- (instancetype)initWithFrame:(NSRect)frame;
@property NSRect frame;
@property(readonly)NSRect bounds;
@property BOOL wantsLayer,hidden;
@property(readonly)CALayer *layer;
@property(copy)NSString *toolTip;
- (void)addSubview:(NSView*)child;
- (void)removeFromSuperview;
@end
@interface NSVisualEffectView:NSView
@property(strong)NSImage *maskImage;
@property NSInteger state,material,blendingMode;
@end
@interface NSGlassEffectView:NSView
@property double cornerRadius;
@property(strong)NSView *contentView;
@end
@interface NSControl:NSView
@property(strong)NSFont *font;
@property NSInteger alignment;
@property(copy)NSString *stringValue;
@property(weak)id target;
@property SEL action;
@property BOOL enabled;
@end
@interface NSTextField:NSControl
+ (instancetype)labelWithString:(NSString*)s;
+ (instancetype)wrappingLabelWithString:(NSString*)s;
@property(strong)NSColor *textColor;
@property long maximumNumberOfLines;
@property NSInteger lineBreakMode;
@end
@interface NSImage:NSObject
+ (instancetype)imageWithSize:(NSSize)size flipped:(BOOL)flipped drawingHandler:(BOOL(^)(NSRect))handler;
+ (instancetype)imageWithSystemSymbolName:(NSString*)name accessibilityDescription:(NSString*)desc;
- (instancetype)initWithContentsOfFile:(NSString*)s;
@property NSSize size;
@property(getter=isTemplate) BOOL template;
@end
@interface NSImageView:NSView
@property(strong)NSImage *image;
@property NSInteger imageScaling;
@end
@interface NSAttributedString:NSObject
-(instancetype)initWithString:(NSString*)s attributes:(NSDictionary*)attributes;
@end
extern NSString * const NSForegroundColorAttributeName,* const NSFontAttributeName;
@interface NSButton:NSControl
@property(copy)NSAttributedString *attributedTitle;
+ (instancetype)buttonWithTitle:(NSString*)t target:(id)obj action:(SEL)a;
+ (instancetype)checkboxWithTitle:(NSString*)t target:(id)obj action:(SEL)a;
@property(copy)NSString *title,*keyEquivalent;
@property(strong)NSImage *image;
@property(strong)NSColor *contentTintColor;
@property BOOL bordered;
@property NSInteger imagePosition;
@property NSInteger state;
@end
@interface NSStatusItem:NSObject
@property(readonly)NSButton *button;
@end
@interface NSStatusBar:NSObject
+ (instancetype)systemStatusBar;
- (NSStatusItem*)statusItemWithLength:(double)length;
@end
@interface NSScreen:NSObject
+ (instancetype)mainScreen;
@property(readonly)NSRect visibleFrame;
@end
@interface NSEvent:NSObject
@property(readonly)NSUInteger type,modifierFlags;
@property(readonly)unsigned short keyCode;
@property(readonly,getter=isARepeat)BOOL repeat;
@end
@interface NSWindow:NSObject
@property(readonly)NSScreen *screen;
- (void)invalidateShadow;
- (void)sendEvent:(NSEvent*)event;
- (BOOL)performKeyEquivalent:(NSEvent*)event;
- (instancetype)initWithContentRect:(NSRect)rect styleMask:(NSUInteger)mask backing:(NSUInteger)store defer:(BOOL)defer;
@property(strong)NSView *contentView;
@property(strong)NSColor *backgroundColor;
@property BOOL opaque,hasShadow,movableByWindowBackground,releasedWhenClosed;
@property NSInteger level;
@property NSUInteger collectionBehavior;
@property(readonly,getter=isVisible) BOOL visible;
@property(readonly)NSRect frame;
- (void)orderOut:(id)sender;
- (void)orderFront:(id)sender;
- (void)makeKeyAndOrderFront:(id)sender;
- (void)setFrame:(NSRect)rect display:(BOOL)display;
- (void)center;
@end
@interface NSOpenPanel:NSWindow
+ (instancetype)openPanel;
@property BOOL canChooseDirectories,canChooseFiles,canCreateDirectories;
@property(readonly)NSURL *URL;
- (NSInteger)runModal;
@end
@interface NSWorkspace:NSObject
+ (instancetype)sharedWorkspace;
- (BOOL)openURL:(NSURL*)url;
@end
@interface NSAlert:NSObject
@property(copy)NSString *messageText,*informativeText;
- (NSButton*)addButtonWithTitle:(NSString*)title;
- (NSInteger)runModal;
@end
@protocol NSApplicationDelegate @end
@class NSPasteboard;
@interface NSApplication:NSObject
@property(strong)id servicesProvider;
+ (instancetype)sharedApplication;
@property(weak)id delegate;
- (BOOL)setActivationPolicy:(NSInteger)p;
- (void)deactivate;
- (void)activateIgnoringOtherApps:(BOOL)yes;
- (void)run;
- (void)terminate:(id)sender;
@end
#define NSApp [NSApplication sharedApplication]
@interface SMAppService:NSObject
+ (instancetype)mainAppService;
@property(readonly)NSInteger status;
- (BOOL)registerAndReturnError:(NSError**)e;
- (BOOL)unregisterAndReturnError:(NSError**)e;
@end
@interface AVCaptureDevice:NSObject
+ (void)requestAccessForMediaType:(NSString*)t completionHandler:(void(^)(BOOL))block;
+ (instancetype)defaultDeviceWithMediaType:(NSString*)t;
@property(readonly)NSString *localizedName,*uniqueID;
@end
extern NSString *const AVMediaTypeAudio;
typedef void *EventHotKeyRef,*EventHandlerCallRef,*EventRef,*EventTargetRef,*EventHandlerRef;
typedef int32_t OSStatus;
typedef struct {uint32_t signature,id;} EventHotKeyID;
typedef struct {uint32_t eventClass,eventKind;} EventTypeSpec;
extern EventTargetRef GetApplicationEventTarget(void);
extern OSStatus InstallEventHandler(EventTargetRef,OSStatus(*)(EventHandlerCallRef,EventRef,void*),uint32_t,const EventTypeSpec*,void*,EventHandlerRef*);
extern OSStatus GetEventParameter(EventRef,uint32_t,uint32_t,uint32_t*,uint32_t,uint32_t*,void*);
extern OSStatus RegisterEventHotKey(uint32_t,uint32_t,EventHotKeyID,EventTargetRef,uint32_t,EventHotKeyRef*);
extern OSStatus UnregisterEventHotKey(EventHotKeyRef);
extern OSStatus RemoveEventHandler(EventHandlerRef);
enum {kEventClassKeyboard=0x6b657962,kEventHotKeyReleased=6,kEventParamDirectObject=0x2d2d2d2d,
      typeEventHotKeyID=0x686b6964,eventNotHandledErr=-9874,NSEventTypeKeyDown=10};
typedef NSInteger SCStreamOutputType;
enum { SCStreamOutputTypeAudio=1,SCStreamOutputTypeMicrophone=2 };
@protocol SCStreamOutput @end
@protocol SCStreamDelegate @end
@interface SCShareableContent:NSObject
+ (void)getShareableContentExcludingDesktopWindows:(BOOL)exclude onScreenWindowsOnly:(BOOL)only completionHandler:(void(^)(SCShareableContent*,NSError*))block;
@property(readonly)NSArray *displays;
@end
@interface SCContentFilter:NSObject
- (instancetype)initWithDisplay:(id)d excludingWindows:(NSArray*)w;
@end
@interface SCStreamConfiguration:NSObject
@property BOOL capturesAudio,captureMicrophone,excludesCurrentProcessAudio,showsCursor;
@property(copy)NSString *microphoneCaptureDeviceID;
@property NSInteger sampleRate,channelCount;
@property NSUInteger width,height;
@property CMTime minimumFrameInterval;
@end
@interface SCStream:NSObject
- (instancetype)initWithFilter:(SCContentFilter*)f configuration:(SCStreamConfiguration*)c delegate:(id)d;
- (BOOL)addStreamOutput:(id)o type:(SCStreamOutputType)t sampleHandlerQueue:(dispatch_queue_t)q error:(NSError**)e;
- (void)startCaptureWithCompletionHandler:(void(^)(NSError*))b;
- (void)stopCaptureWithCompletionHandler:(void(^)(NSError*))b;
@end
#endif
