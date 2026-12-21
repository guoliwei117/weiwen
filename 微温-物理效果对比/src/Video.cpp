#define WIN32_LEAN_AND_MEAN
#include <Windows.h>
#include <mfapi.h>
#include <mfidl.h>
#include <mfreadwrite.h>
#include <mferror.h>
#include <wrl/client.h>
#include <cstdint>
#include <cstring>
using Microsoft::WRL::ComPtr;

struct Track {
ComPtr<IMFSinkWriter> writer;
DWORD stream;
int width,height,fps;
#define OK(expr) do{ HRESULT hr=(expr); if(FAILED(hr))return hr; }while(false)

HRESULT Geometry(IMFMediaType *t, const GUID& codec)
{
    OK(t->SetGUID(MF_MT_MAJOR_TYPE,MFMediaType_Video));
    OK(t->SetGUID(MF_MT_SUBTYPE,codec));
    OK(MFSetAttributeSize(t,MF_MT_FRAME_SIZE,width,height));
    OK(MFSetAttributeRatio(t,MF_MT_FRAME_RATE,fps,1));
    OK(MFSetAttributeRatio(t,MF_MT_PIXEL_ASPECT_RATIO,1,1));
    OK(t->SetUINT32(MF_MT_INTERLACE_MODE,MFVideoInterlace_Progressive));
    return S_OK;
}

HRESULT StartVideo(LPCWSTR path,int w,int h,int fr)
{
    width=w;height=h;fps=fr;
    OK(MFStartup(MF_VERSION));
    ComPtr<IMFAttributes> attrs;
    OK(MFCreateAttributes(&attrs,2));
    OK(attrs->SetUINT32(MF_SINK_WRITER_DISABLE_THROTTLING,TRUE));
    OK(MFCreateSinkWriterFromURL(path,nullptr,attrs.Get(),&writer));
    ComPtr<IMFMediaType> out;
    OK(MFCreateMediaType(&out));
    OK(Geometry(out.Get(),MFVideoFormat_H264));
    OK(out->SetUINT32(MF_MT_AVG_BITRATE,width>1000?9200000:4800000));
    OK(writer->AddStream(out.Get(),&stream));
    ComPtr<IMFMediaType> in;
    OK(MFCreateMediaType(&in));
    OK(Geometry(in.Get(),MFVideoFormat_RGB32));
    OK(in->SetUINT32(MF_MT_DEFAULT_STRIDE,static_cast<UINT32>(-w*4)));
    OK(writer->SetInputMediaType(stream,in.Get(),nullptr));
    OK(writer->BeginWriting());
    return S_OK;
}
HRESULT WriteFrame(const uint8_t* data,int id,int srcStride)
{
    DWORD stride=width*4,len=height*stride;
    ComPtr<IMFMediaBuffer> buffer;
    OK(MFCreateMemoryBuffer(len,&buffer));
    BYTE* pixels=nullptr;
    OK(buffer->Lock(&pixels,nullptr,nullptr));
    for(int y=0;y<height;y++)
        std::memcpy(pixels+(height-y-1)*stride,data+y*srcStride,stride);
    OK(buffer->Unlock());
    OK(buffer->SetCurrentLength(len));
    ComPtr<IMFSample> sample;
    OK(MFCreateSample(&sample));
    OK(sample->AddBuffer(buffer.Get()));
    OK(sample->SetSampleTime((int64_t)id*10000000/fps));
    OK(sample->SetSampleDuration((int64_t)(id+1)*10000000/fps-(int64_t)id*10000000/fps));
    OK(writer->WriteSample(stream,sample.Get()));
    return S_OK;
}
HRESULT FinishVideo()
{
    if(!writer)return E_FAIL;
    HRESULT hr=writer->Finalize();writer.Reset();MFShutdown();return hr;
}
};
static Track tracks[3];
extern "C" __declspec(dllexport) HRESULT BeginTrack(int i,LPCWSTR path,int w,int h,int fps){
    if(i<0||i>2)return E_INVALIDARG;
    return tracks[i].StartVideo(path,w,h,fps);
}
extern "C" __declspec(dllexport) HRESULT SendFrame(const uint8_t* data,int id){
    int stride=tracks[0].width*4;
    OK(tracks[0].WriteFrame(data,id,stride));
    OK(tracks[1].WriteFrame(data,id,stride));
    OK(tracks[2].WriteFrame(data+stride/2,id,stride));
    return S_OK;
}
extern "C" __declspec(dllexport) HRESULT EndTrack(int i){
    if(i<0||i>2)return E_INVALIDARG;
    return tracks[i].FinishVideo();
}
