"use client";
import {useEffect,useState} from "react";
export default function LocalAuthGate({children}:{children:React.ReactNode}) {
 const [checked,setChecked]=useState(false);
 const [ready,setReady]=useState(false),[error,setError]=useState("");
 const [username,setUsername]=useState(""),[password,setPassword]=useState(""),[busy,setBusy]=useState(false);
 useEffect(() => { const expired = () => { setReady(false); setPassword(""); setError("Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại."); }; window.addEventListener("finance-session-expired", expired); return () => window.removeEventListener("finance-session-expired", expired); }, []);
 useEffect(()=>{let alive=true;fetch("/api/auth/me",{credentials:"same-origin",cache:"no-store"}).then(r=>{if(r.ok){if(alive)setReady(true)}else if(r.status!==401)throw new Error("Không kết nối được API Finance.")}).catch(e=>{if(alive)setError(e.message)}).finally(()=>{if(alive)setChecked(true)});return()=>{alive=false}},[]);
 async function submit(event:React.FormEvent){event.preventDefault();setBusy(true);setError("");try{
  const headers:Record<string,string>={"Content-Type":"application/json","X-Finance-Client":"web"};
  
  const response=await fetch("/api/auth/login",{method:"POST",credentials:"same-origin",headers,body:JSON.stringify({username:username.trim(),password})});
  if(!response.ok){const body=await response.json().catch(()=>({}));throw new Error(body.message??body.detail??"Sai tài khoản hoặc mật khẩu.")}
  window.location.replace(window.location.pathname==="/login"?"/":window.location.href);
 }catch(e){setError(e instanceof Error?e.message:"Đăng nhập thất bại.");setBusy(false)}}
 if(ready)return <>{children}</>;
 return <main style={{minHeight:"100vh",display:"grid",placeItems:"center",padding:24,background:"#f3f5f9",color:"#18283f",fontFamily:"Arial,sans-serif"}}><section style={{width:"100%",maxWidth:900,display:"flex",flexWrap:"wrap",gap:24}}><form method="post" onSubmit={submit} style={{flex:"1 1 320px",background:"white",border:"1px solid #dce4ef",borderRadius:12,padding:28,display:"grid",gap:18}}><div><h1 style={{fontSize:24,fontWeight:700}}>NexusOMS · Finance</h1><p style={{marginTop:8,color:"#63758c"}}>Đăng nhập độc lập · Tài khoản của phân hệ</p></div><label>Tên đăng nhập<input name="username" disabled={!checked||busy} required autoComplete="username" value={username} onChange={e=>setUsername(e.target.value)} style={control}/></label><label>Mật khẩu<input name="password" disabled={!checked||busy} required type="password" autoComplete="current-password" value={password} onChange={e=>setPassword(e.target.value)} style={control}/></label>{error&&<p role="alert" style={{color:"#a92525"}}>{error}</p>}<button disabled={!checked||busy} style={{...control,background:"#2459e6",color:"white",fontWeight:700,cursor:"pointer"}}>{busy?"Đang đăng nhập…":"Đăng nhập"}</button></form>{process.env.NODE_ENV === "development"&&<aside style={{flex:"1 1 300px",background:"white",border:"1px solid #dce4ef",borderRadius:12,padding:28}}><h2 style={{fontSize:20,fontWeight:700}}>Tài khoản demo</h2><p style={{margin:"12px 0"}}>Mật khẩu chung: <strong>FinanceDemo!2026</strong></p><div style={{display:"grid",gap:10}}>{[["maker", "Người lập"], ["checker", "Người duyệt"], ["controller", "Kiểm soát"], ["admin", "Quản trị"], ["viewer", "Chỉ xem"]].map(([id,label])=><button key={id} type="button" onClick={()=>{setUsername(id);setPassword("FinanceDemo!2026");setError("")}} style={{...control,textAlign:"left",cursor:"pointer"}}><strong>{id}</strong> · {label}</button>)}</div></aside>}</section></main>
}
const control={display:"block",width:"100%",padding:10,minHeight:42,border:"1px solid #dce4ef",borderRadius:8,marginTop:7,background:"white",font:"inherit",color:"#18283f"};
