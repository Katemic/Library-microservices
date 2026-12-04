// Keycloak is injected so the provisioning workflow can be unit tested without a server.
export function createSession(keycloak) {
  let initPromise, refreshPromise, provisioning;
  const redirectUri=()=>window.location.origin+'/';
  async function refresh(min=30) {
    if(!keycloak.authenticated) throw new Error('Please sign in.');
    if(refreshPromise) { await refreshPromise; if(min!==-1) return; }
    refreshPromise=keycloak.updateToken(min);
    try { await refreshPromise; } finally { refreshPromise=null; }
  }
  async function accessToken() { await refresh(); if(!keycloak.token) throw new Error('Access token unavailable. Sign in again.'); return keycloak.token; }
  async function provision(api) {
    if(provisioning) return provisioning;
    provisioning=(async()=>{
      const profile=await api.profile();
      if(!profile?.isActive || !Number.isInteger(profile.id)||profile.id<=0) throw new Error('No active library profile was returned.');
      if(profile.refreshRequired || Number(keycloak.tokenParsed?.library_user_id)!==profile.id) await refresh(-1);
      if(Number(keycloak.tokenParsed?.library_user_id)!==profile.id) throw new Error('The library ID is not in the refreshed token. Check the library-frontend user attribute mapper, then retry or sign out and back in.');
      const me=await api.me();
      if(me.libraryUserId!==profile.id||me.userId!==profile.keycloakSubject||me.authenticated!==true) throw new Error('The API identity and library profile do not match.');
      return {...profile,isAdmin:me.isAdmin===true};
    })();
    try{return await provisioning;}finally{provisioning=null;}
  }
  return {
    init:()=>initPromise??=keycloak.init({onLoad:'check-sso',pkceMethod:'S256',checkLoginIframe:false,responseMode:'query',redirectUri:redirectUri()}),
    accessToken,refresh,provision,
    login:()=>keycloak.login({redirectUri:redirectUri()}),register:()=>keycloak.register({redirectUri:redirectUri()}),google:()=>keycloak.login({idpHint:'google',redirectUri:redirectUri()}),logout:()=>keycloak.logout({redirectUri:redirectUri()}),
    authenticated:()=>keycloak.authenticated===true,
    onExpired:fn=>{keycloak.onTokenExpired=()=>refresh().catch(fn);}
  };
}
