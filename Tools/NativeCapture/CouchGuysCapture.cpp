// Windows x64 runtime encoder. Uses OS H.264/AAC codecs; no Editor/Unity dependencies.
#define WIN32_LEAN_AND_MEAN
#define NOMINMAX
#include <windows.h>
#include <mfapi.h>
#include <mfidl.h>
#include <mfreadwrite.h>
#include <wrl/client.h>
#include <algorithm>
#include <cmath>
#include <cstdint>
#include <cstring>
#include <memory>
using Microsoft::WRL::ComPtr;
#define API extern "C" __declspec(dllexport)
#define CHECK(call) do { HRESULT hr_ = (call); if (FAILED(hr_)) return hr_; } while (0)

struct Capture {
    ComPtr<IMFSinkWriter> writer;
    ComPtr<IMFSample> previousVideo;
    DWORD video = 0, audio = 0;
    int width = 0, height = 0, channels = 0, sampleRate = 0, fps = 0;
    LONGLONG lastVideo = -1, lastAudio = -1, audioEnd = 0;
    bool com = false, mf = false, finished = false, withAudio = false;
    ~Capture() { previousVideo.Reset(); writer.Reset(); if (mf) MFShutdown(); if (com) CoUninitialize(); }

    HRESULT Initialize(const wchar_t* path, int w, int h, int rate, int bitrate, int audioRate, int audioChannels) {
        if (!path || w < 16 || h < 16 || w > 3840 || h > 2160 || (w & 1) || (h & 1) || rate < 1 || rate > 60 || bitrate < 100000) return E_INVALIDARG;
        if (audioChannels && ((audioChannels != 1 && audioChannels != 2) || (audioRate != 44100 && audioRate != 48000))) return E_INVALIDARG;
        CHECK(CoInitializeEx(nullptr, COINIT_MULTITHREADED)); com = true;
        CHECK(MFStartup(MF_VERSION)); mf = true;
        width = w; height = h; fps = rate; channels = audioChannels; sampleRate = audioRate; withAudio = channels != 0;
        ComPtr<IMFAttributes> attrs;
        CHECK(MFCreateAttributes(&attrs, 3));
        CHECK(attrs->SetUINT32(MF_READWRITE_ENABLE_HARDWARE_TRANSFORMS, TRUE));
        CHECK(attrs->SetUINT32(MF_SINK_WRITER_DISABLE_THROTTLING, TRUE));
        CHECK(MFCreateSinkWriterFromURL(path, nullptr, attrs.Get(), &writer));
        ComPtr<IMFMediaType> output, input;
        CHECK(MFCreateMediaType(&output));
        CHECK(output->SetGUID(MF_MT_MAJOR_TYPE, MFMediaType_Video));
        CHECK(output->SetGUID(MF_MT_SUBTYPE, MFVideoFormat_H264));
        CHECK(output->SetUINT32(MF_MT_AVG_BITRATE, bitrate));
        CHECK(output->SetUINT32(MF_MT_INTERLACE_MODE, MFVideoInterlace_Progressive));
        CHECK(MFSetAttributeSize(output.Get(), MF_MT_FRAME_SIZE, w, h));
        CHECK(MFSetAttributeRatio(output.Get(), MF_MT_FRAME_RATE, rate, 1));
        CHECK(MFSetAttributeRatio(output.Get(), MF_MT_PIXEL_ASPECT_RATIO, 1, 1));
        CHECK(writer->AddStream(output.Get(), &video));
        CHECK(MFCreateMediaType(&input));
        CHECK(input->SetGUID(MF_MT_MAJOR_TYPE, MFMediaType_Video));
        CHECK(input->SetGUID(MF_MT_SUBTYPE, MFVideoFormat_RGB32));
        CHECK(input->SetUINT32(MF_MT_INTERLACE_MODE, MFVideoInterlace_Progressive));
        CHECK(input->SetUINT32(MF_MT_DEFAULT_STRIDE, w * 4));
        CHECK(MFSetAttributeSize(input.Get(), MF_MT_FRAME_SIZE, w, h));
        CHECK(MFSetAttributeRatio(input.Get(), MF_MT_FRAME_RATE, rate, 1));
        CHECK(MFSetAttributeRatio(input.Get(), MF_MT_PIXEL_ASPECT_RATIO, 1, 1));
        CHECK(writer->SetInputMediaType(video, input.Get(), nullptr));
        if (withAudio) {
            output.Reset(); input.Reset();
            CHECK(MFCreateMediaType(&output));
            CHECK(output->SetGUID(MF_MT_MAJOR_TYPE, MFMediaType_Audio));
            CHECK(output->SetGUID(MF_MT_SUBTYPE, MFAudioFormat_AAC));
            CHECK(output->SetUINT32(MF_MT_AUDIO_NUM_CHANNELS, channels));
            CHECK(output->SetUINT32(MF_MT_AUDIO_SAMPLES_PER_SECOND, sampleRate));
            CHECK(output->SetUINT32(MF_MT_AUDIO_BITS_PER_SAMPLE, 16));
            CHECK(output->SetUINT32(MF_MT_AUDIO_AVG_BYTES_PER_SECOND, channels == 1 ? 12000 : 24000));
            CHECK(output->SetUINT32(MF_MT_AAC_PAYLOAD_TYPE, 0));
            CHECK(writer->AddStream(output.Get(), &audio));
            CHECK(MFCreateMediaType(&input));
            CHECK(input->SetGUID(MF_MT_MAJOR_TYPE, MFMediaType_Audio));
            CHECK(input->SetGUID(MF_MT_SUBTYPE, MFAudioFormat_PCM));
            CHECK(input->SetUINT32(MF_MT_AUDIO_NUM_CHANNELS, channels));
            CHECK(input->SetUINT32(MF_MT_AUDIO_SAMPLES_PER_SECOND, sampleRate));
            CHECK(input->SetUINT32(MF_MT_AUDIO_BITS_PER_SAMPLE, 16));
            CHECK(input->SetUINT32(MF_MT_AUDIO_BLOCK_ALIGNMENT, channels * 2));
            CHECK(input->SetUINT32(MF_MT_AUDIO_AVG_BYTES_PER_SECOND, sampleRate * channels * 2));
            CHECK(writer->SetInputMediaType(audio, input.Get(), nullptr));
        }
        return writer->BeginWriting();
    }
    HRESULT Video(const unsigned char* rgba, int length, LONGLONG timestamp, bool flip) {
        if (finished || !rgba || length != width * height * 4 || timestamp < 0 || timestamp <= lastVideo) return E_INVALIDARG;
        ComPtr<IMFMediaBuffer> buffer;
        ComPtr<IMFSample> sample;
        CHECK(MFCreateMemoryBuffer(length, &buffer));
        BYTE* dst = nullptr;
        CHECK(buffer->Lock(&dst, nullptr, nullptr));
        for (int y = 0; y < height; ++y) {
            const BYTE* src = rgba + (flip ? height - y - 1 : y) * width * 4;
            BYTE* row = dst + y * width * 4;
            for (int x = 0; x < width; ++x) { row[x*4] = src[x*4+2]; row[x*4+1] = src[x*4+1]; row[x*4+2] = src[x*4]; row[x*4+3] = 255; }
        }
        CHECK(buffer->Unlock()); CHECK(buffer->SetCurrentLength(length));
        CHECK(MFCreateSample(&sample)); CHECK(sample->AddBuffer(buffer.Get())); CHECK(sample->SetSampleTime(timestamp));
        if (previousVideo) {
            CHECK(previousVideo->SetSampleDuration(timestamp - lastVideo));
            CHECK(writer->WriteSample(video, previousVideo.Get()));
        }
        previousVideo = sample; lastVideo = timestamp;
        return S_OK;
    }
    HRESULT Audio(const float* floats, int count, LONGLONG timestamp) {
        if (!withAudio || finished || !floats || count <= 0 || count % channels || timestamp < 0) return E_INVALIDARG;
        timestamp = std::max(timestamp, audioEnd); // preserve monotonic stream timing under callback jitter
        int bytes = count * 2;
        ComPtr<IMFMediaBuffer> buffer;
        ComPtr<IMFSample> sample;
        CHECK(MFCreateMemoryBuffer(bytes, &buffer));
        BYTE* data = nullptr; CHECK(buffer->Lock(&data, nullptr, nullptr));
        auto pcm = reinterpret_cast<short*>(data);
        for (int i = 0; i < count; ++i) pcm[i] = static_cast<short>(std::max(-1.0f, std::min(1.0f, std::isfinite(floats[i]) ? floats[i] : 0.0f)) * 32767);
        CHECK(buffer->Unlock()); CHECK(buffer->SetCurrentLength(bytes));
        CHECK(MFCreateSample(&sample)); CHECK(sample->AddBuffer(buffer.Get())); CHECK(sample->SetSampleTime(timestamp));
        LONGLONG duration = static_cast<LONGLONG>(count / channels) * 10000000 / sampleRate;
        CHECK(sample->SetSampleDuration(duration)); CHECK(writer->WriteSample(audio, sample.Get()));
        lastAudio = timestamp; audioEnd = timestamp + duration;
        return S_OK;
    }
    HRESULT Finish() {
        if (finished) return S_OK;
        finished = true;
        if (previousVideo) {
            CHECK(previousVideo->SetSampleDuration(10000000 / fps));
            CHECK(writer->WriteSample(video, previousVideo.Get())); previousVideo.Reset();
        }
        if (lastVideo < 0) return E_UNEXPECTED;
        return writer->Finalize();
    }
};
API int __cdecl cg_capture_create(const wchar_t* path, int w, int h, int fps, int bitrate, int sampleRate, int channels, Capture** result) {
    if (!result) return E_POINTER; *result = nullptr;
    try { auto capture = std::make_unique<Capture>(); HRESULT hr = capture->Initialize(path, w, h, fps, bitrate, sampleRate, channels); if (FAILED(hr)) return hr; *result = capture.release(); return S_OK; }
    catch (...) { return E_OUTOFMEMORY; }
}
API int __cdecl cg_capture_video(Capture* c, const unsigned char* rgba, int length, int64_t time, int flip) { return c ? c->Video(rgba, length, time, flip != 0) : E_POINTER; }
API int __cdecl cg_capture_audio(Capture* c, const float* samples, int count, int64_t time) { return c ? c->Audio(samples, count, time) : E_POINTER; }
API int __cdecl cg_capture_finish(Capture* c) { return c ? c->Finish() : E_POINTER; }
API void __cdecl cg_capture_destroy(Capture* c) { delete c; }
