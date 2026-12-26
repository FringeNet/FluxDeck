#include "FvSDK.h"
// x64 bridge for the public FrameView SDK. Read the existing provider only.
// No settings, benchmark, overlay, service, game or tracing controls.
#define API extern "C" __declspec(dllexport) unsigned int __cdecl
struct Point {
    unsigned int metric, pid;
    unsigned long long swap, ticks;
    double value;
};
static_assert(sizeof(Samples)==24 && sizeof(AvgFPS)==56 && sizeof(Point)==32, "Unexpected FrameView ABI");

API NeonOpen(FvSession *session) {
    *session=nullptr;
    auto rc=FvSDK_Initialize();
    if(rc!=FV_SUCCESS) return rc;
    rc=FvSDK_CreateSession(session);
    if(rc==FV_SUCCESS) {
        FvMetricType metrics[]={eAvgFPS,eFPS99,eRenderPresentLatency,eRenderLatency,eAvgSWPCLatency,eCPUPkgTemp};
        rc=FvSDK_EnableMetrics(*session,metrics,sizeof(metrics)/sizeof(metrics[0]));
        if(rc==FV_SUCCESS)return rc;
        FvSDK_DestroySession(*session);
        *session=nullptr;
    }
    FvSDK_Shutdown();
    return rc;
}
API NeonClose(FvSession session) {
    if(session)FvSDK_DestroySession(session);
    return FvSDK_Shutdown();
}
template<typename T>
static Point row(FvMetricType type,const T &v){
    return {static_cast<unsigned int>(type),static_cast<unsigned int>(v.mFPS.PID),
            v.mFPS.SwapChain,v.mTimestamp,v.mFPS.AvgFPS};
}
static Point row(FvMetricType type,const CPUPkgTemp &v){
    return {static_cast<unsigned int>(type),0,0,v.mTimestamp,v.mCPUPkgTemp};
}
template<typename T>
static void collect(FvSession session,FvMetricType type,Point *output,unsigned int capacity,unsigned int &total) {
    Samples block;
    block.type=type;
    auto rc=FvSDK_ReadData(session,&block,1);
    if(rc!=FV_MORE_DATA && rc!=FV_INSUFFICIENT_BUFFER && rc!=FV_SUCCESS)return;
    if(!block.mNumSamples || block.mNumSamples>256)return;
    T data[256];
    block.mData=data;
    rc=FvSDK_ReadData(session,&block,1);
    if(rc!=FV_SUCCESS || block.mNumSamples>256)return;
    for(unsigned int i=0;i<block.mNumSamples && total<capacity;++i)
        output[total++]=row(type,data[i]);
}
API NeonPoll(FvSession session,Point *output,unsigned int capacity,unsigned int *count){
    *count=0;
    auto rc=FvSDK_SampleData(session,FVSDK_SAMPLEDATA_DONOTWAIT);
    if(rc!=FV_SUCCESS)return rc;
    collect<CPUPkgTemp>(session,eCPUPkgTemp,output,capacity,*count);
    collect<AvgFPS>(session,eAvgFPS,output,capacity,*count);
    collect<FPS99>(session,eFPS99,output,capacity,*count);
    collect<AvgSWPCLatency>(session,eAvgSWPCLatency,output,capacity,*count);
    collect<RenderPresentLatency>(session,eRenderPresentLatency,output,capacity,*count);
    collect<RenderLatency>(session,eRenderLatency,output,capacity,*count);
    return FV_SUCCESS;
}
