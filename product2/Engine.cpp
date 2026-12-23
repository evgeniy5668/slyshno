// This process owns the model. stdout carries progress to Jobs.cs.
// Publish the result without overwriting an existing meeting.
#define NOMINMAX
#include "../shared/Progress.h"
#include <windows.h>
#include <bcrypt.h>
#include <sherpa-onnx/c-api/c-api.h>
#include <filesystem>
#include <fstream>
#include <sstream>
#include <algorithm>
#include <numeric>
#include <cmath>
#include <memory>
#include <vector>
#include <string>
#include <iostream>
#include <iomanip>
#include <stdexcept>
#pragma comment(lib,"bcrypt.lib")
namespace fs=std::filesystem;
using namespace std;
using Position=long long;
constexpr int rate=16000, chunk=rate*60, frame=320;

string readFile(const fs::path& file){
    ifstream f(file,ios::binary);
    if(!f) throw ios::failure("read");
    string s((istreambuf_iterator<char>(f)),{});
    if(s.compare(0,3,"\xEF\xBB\xBF")==0)s.erase(0,3);
    return s;
}

void check(const fs::path& file,const string& expected){
    ifstream f(file,ios::binary);
    BCRYPT_ALG_HANDLE alg=nullptr;
    BCRYPT_HASH_HANDLE hash=nullptr;
    if(!f || BCryptOpenAlgorithmProvider(&alg,BCRYPT_SHA256_ALGORITHM,nullptr,0) ||
       BCryptCreateHash(alg,&hash,nullptr,0,nullptr,0,0))throw runtime_error("checksum");
    vector<unsigned char> buf(262144);
    while(f.read((char*)buf.data(),buf.size()) || f.gcount()){
        if(BCryptHashData(hash,buf.data(),(ULONG)f.gcount(),0))throw runtime_error("hash");
    }
    unsigned char result[32];
    auto status=BCryptFinishHash(hash,result,sizeof(result),0);
    BCryptDestroyHash(hash);BCryptCloseAlgorithmProvider(alg,0);
    ostringstream hexstr;
    for(auto byte:result)hexstr<<hex<<setfill('0')<<setw(2)<<(int)byte;
    if(status || hexstr.str()!=expected)throw runtime_error("damaged model");
}

string timecode(Position samples){
    auto seconds=samples/rate;
    ostringstream out;
    out<<setfill('0')<<setw(2)<<seconds/3600<<':'<<setw(2)<<seconds/60%60<<':'<<setw(2)<<seconds%60;
    return out.str();
}
struct Phrase { Position at; int channel; string text; };
using Recognizer=unique_ptr<const SherpaOnnxOfflineRecognizer,decltype(&SherpaOnnxDestroyOfflineRecognizer)>;
Recognizer create(){
    check("model.int8.onnx","d5fea8df94263c285e54b21e5774b707c707192d3bdbeffd7b1eb07fb6743b35");
    check("tokens.txt","142de7570b3de5b3035ce111a89c228e80e6085273731d944093ddf24fa539cd");
    SherpaOnnxOfflineRecognizerConfig config{};
    config.feat_config.sample_rate=rate;
    config.feat_config.feature_dim=64;
    config.model_config.nemo_ctc.model="model.int8.onnx";
    config.model_config.tokens="tokens.txt";
    config.model_config.num_threads=3;
    config.model_config.provider="cpu";
    config.decoding_method="greedy_search";
    Recognizer rec(SherpaOnnxCreateOfflineRecognizer(&config),SherpaOnnxDestroyOfflineRecognizer);
    if(!rec)throw runtime_error("model");
    return rec;
}
string decode(const Recognizer& rec,const float* samples,int size){
    unique_ptr<const SherpaOnnxOfflineStream,decltype(&SherpaOnnxDestroyOfflineStream)>
        stream(SherpaOnnxCreateOfflineStream(rec.get()),SherpaOnnxDestroyOfflineStream);
    if(!stream)throw runtime_error("stream");
    SherpaOnnxAcceptWaveformOffline(stream.get(),rate,samples,size);
    SherpaOnnxDecodeOfflineStream(rec.get(),stream.get());
    unique_ptr<const SherpaOnnxOfflineRecognizerResult,decltype(&SherpaOnnxDestroyOfflineRecognizerResult)>
        result(SherpaOnnxGetOfflineStreamResult(stream.get()),SherpaOnnxDestroyOfflineRecognizerResult);
    if(!result || !result->text)throw runtime_error("result");
    istringstream words(result->text);
    string text,word;
    while(words>>word){if(!text.empty())text+=' ';text+=word;}
    if(!any_of(text.begin(),text.end(),[](unsigned char c){return isalnum(c)||c==0xd0||c==0xd1;}))return {};
    return text;
}

// Keep unconsumed frames across minute boundaries. Prefer a 640 ms pause;
// in continuous speech cut at the quietest 120 ms in the last six seconds.
void track(const fs::path& job,int ch,Position length,const Recognizer& rec,vector<Phrase>& lines){
    vector<float> audio;
    audio.reserve(chunk+rate*22);
    Position origin=0;
    vector<short> pcm(chunk);
    for(Position pos=0;pos<length;pos+=chunk){
        const int count=(int)min<Position>(chunk,length-pos);
        fs::path path=job/(to_string(ch)+"-"+to_string(pos/chunk)+".pcm");
        if(fs::file_size(path)!=2ull*count)throw runtime_error("truncated");
        ifstream file(path,ios::binary);
        if(!file.read((char*)pcm.data(),count*2))throw ios::failure("pcm");
        for(int i=0;i<count;i++)audio.push_back(pcm[i]/32768.f);
        int consumed=0;
        while(consumed<(int)audio.size()){
            const float* p=audio.data()+consumed;
            int n=min((int)audio.size()-consumed,rate*22);
            vector<float> power;
            for(int i=0;i<n;i+=frame){
                double sum=0;
                for(int j=i;j<min(i+frame,n);j++)sum+=p[j]*p[j];
                power.push_back((float)sqrt(sum/frame));
            }
            auto sorted=power;
            auto percentile=sorted.begin()+sorted.size()/10;
            nth_element(sorted.begin(),percentile,sorted.end());
            auto threshold=clamp(*percentile*2,.00045f,.005f);
            int first=-1,last=-1,cut=n;
            for(int i=0;i<(int)power.size();i++){
                if(power[i]<=threshold)continue;
                if(first<0)first=i;
                if(last>=0 && i-last>=32){cut=(last+15)*frame;break;}
                last=i;
            }
            if(first>=0){
                if(cut==n && n==rate*22 && first>=25){
                    cut=(first-12)*frame;
                }else if(cut==n && n==rate*22 && last<(int)power.size()-16){
                    cut=(last+15)*frame;
                }else if(cut==n && n==rate*22){
                    float best=1e10f;
                    for(int i=800;i<(int)power.size()-5;i++){
                        float total=accumulate(power.begin()+i-3,power.begin()+i+3,0.f);
                        if(total<best){best=total;cut=i*frame;}
                    }
                }else if(cut==n && pos+count<length)break;
                int start=max(0,first-12)*frame;
                if(cut-start>1600){
                    auto text=decode(rec,p+start,cut-start);
                    if(!text.empty())lines.push_back({origin+first*frame,ch,text});
                }
            }
            consumed+=cut;origin+=cut;
            cout<<speechProgress(ch,origin,length)<<endl;
        }
        audio.erase(audio.begin(),audio.begin()+consumed);
    }
    if(origin!=length)throw runtime_error("incomplete");
}

void durable(const fs::path& path,const string& data){
    HANDLE f=CreateFileW(path.c_str(),GENERIC_WRITE,0,nullptr,CREATE_NEW,FILE_ATTRIBUTE_NORMAL,nullptr);
    if(f==INVALID_HANDLE_VALUE)throw ios::failure("create");
    DWORD written=0;
    bool ok=WriteFile(f,data.data(),(DWORD)data.size(),&written,nullptr) && written==data.size() && FlushFileBuffers(f);
    CloseHandle(f);
    if(!ok || readFile(path)!=data)throw ios::failure("verification");
}
void save(const fs::path& job,vector<Phrase>& lines,Position length){
    string folder,date;
    istringstream config(readFile(job/"info"));
    getline(config,folder);getline(config,date);
    if(!folder.empty() && folder.back()=='\r')folder.pop_back();
    if(!date.empty() && date.back()=='\r')date.pop_back();
    auto root=fs::u8path(folder);
    if(!root.is_absolute() || !fs::is_directory(root))throw ios::failure("folder");
    root/="Meetings";
    fs::create_directory(root);
    stable_sort(lines.begin(),lines.end(),[](auto& a,auto& b){return a.at<b.at;});
    string body="# Встреча · "+date+"\n\nДлительность записи · "+timecode(length);
    for(const auto& item:lines){
        if(item.at<0 || item.at>=length || item.text.empty())throw runtime_error("timestamp");
        body+="\n\n["+timecode(item.at)+"] "+(item.channel?"Я":"Собеседники")+"\n"+item.text;
    }
    body+='\n';
    auto name=job.filename().wstring();
    auto tmp=root/(L"."+name+L"-"+to_wstring(GetCurrentProcessId())+L".tmp");
    durable(tmp,body);
    fs::path target;
    for(int i=0;;i++){
        auto suffix=i?L" ("+to_wstring(i)+L")":L"";
        target=root/(name.substr(0,19)+L"_Встреча"+suffix+L".md");
        if(MoveFileExW(tmp.c_str(),target.c_str(),MOVEFILE_WRITE_THROUGH))break;
        DWORD err=GetLastError();
        if(i>=9999 || (err!=ERROR_FILE_EXISTS && err!=ERROR_ALREADY_EXISTS)){
            DeleteFileW(tmp.c_str());throw ios::failure("rename");
        }
    }
    if(readFile(target)!=body)throw ios::failure("final verification");
    auto marker=job/("result-"+to_string(GetCurrentProcessId())+".tmp");
    durable(marker,target.u8string());
    if(!MoveFileExW(marker.c_str(),(job/"done").c_str(),MOVEFILE_WRITE_THROUGH))throw ios::failure("marker");
}

int wmain(int argc,wchar_t** argv){
    if(argc!=2)return 4;
    try{
        fs::path job=fs::absolute(argv[1]);
        wchar_t exe[32768];
        GetModuleFileNameW(nullptr,exe,32768);
        fs::current_path(fs::path(exe).parent_path());
        if(fs::exists(job/"done"))return 4;
        auto length=stoll(readFile(job/"ready"));
        if(length<=0)return 2;
        if(speechProgress(0,0,length)<0)return 4;
        auto model=create();
        vector<Phrase> lines;
        for(int c=0;c<2;c++){
            cout<<speechProgress(c,0,length)<<endl;
            track(job,c,length,model,lines);
        }
        if(lines.empty())return 2;
        cout<<99<<endl;
        save(job,lines,length);
        return 0;
    } catch(const fs::filesystem_error&){return 3;}
      catch(const ios::failure&){return 3;}
      catch(const exception&){return 4;}
}
