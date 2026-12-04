// The only browser-to-backend transport. No credentials in storage or URL.
export class ApiError extends Error {
  constructor(message, status, requestId) { super(message); this.name='ApiError'; this.status=status; this.requestId=requestId; }
}
export function positiveId(value) { const n=Number(value); if(!Number.isSafeInteger(n)||n<1||n>2147483647) throw new Error('A valid positive library ID is required.'); return n; }
function problem(body,status) {
  if(status===401) return 'Your session is not valid. Sign in again.';
  if(status===403) return 'You do not have permission for this operation.';
  if(status===429) return 'Too many requests. Wait a minute before trying again.';
  if(typeof body==='string' && body.trim() && !body.trim().startsWith('<')) return body.slice(0,500);
  if(body?.errors && !Array.isArray(body.errors)) return Object.values(body.errors).flat().join(' ').slice(0,500);
  return body?.message || body?.detail || body?.title || `Request failed (HTTP ${status}).`;
}
export function createApi(config, session, fetcher=globalThis.fetch) {
  async function request(service,path,{method='GET',body,auth=true,empty404=false,timeout=20000}={}) {
    if(!config.bases[service]||!path.startsWith('/')||path.startsWith('//')) throw new Error('Invalid API path.');
    const headers={Accept:'application/json'};
    if(auth) { const token=await session.accessToken(); if(!token) throw new Error('Sign in first.'); headers.Authorization=`Bearer ${token}`; }
    if(body!==undefined) headers['Content-Type']='application/json';
    const controller=new AbortController(); const timer=setTimeout(()=>controller.abort(),timeout);
    try {
      const response=await fetcher(config.bases[service]+path,{method,headers,body:body===undefined?undefined:JSON.stringify(body),signal:controller.signal,cache:'no-store',redirect:'error'});
      const text=await response.text(); let data=null;
      if(text) { try { data=JSON.parse(text); } catch { data=text; } }
      if(empty404&&response.status===404&&!/no route matched/i.test(String(data?.message||''))) return [];
      if(!response.ok) throw new ApiError(problem(data,response.status),response.status,response.headers.get('X-Kong-Request-Id'));
      if(typeof data==='string' && data.trim().startsWith('<')) throw new ApiError('The API returned HTML instead of JSON. Check your gateway URL.',response.status);
      return data;
    } catch(e) { if(e instanceof ApiError) throw e; if(e.name==='AbortError') throw new Error('The request timed out. Check the current records before retrying a write.'); if(e instanceof TypeError) throw new Error('Cannot reach the API. Check the backend, Kong and browser CORS. For a write, check the records before retrying.'); throw e; }
    finally { clearTimeout(timer); }
  }
  async function graphql(query,variables={},auth=false) {
    const result=await request('catalog','/graphql',{method:'POST',body:{query,variables},auth});
    if(result?.errors?.length) throw new ApiError(result.errors.map(e=>e.message).join(' '),result.errors.some(e=>e.extensions?.code==='AUTH_NOT_AUTHENTICATED')?401:result.errors.some(e=>e.extensions?.code==='AUTH_NOT_AUTHORIZED')?403:400);
    if(!result?.data) throw new Error('GraphQL did not return data.'); return result.data;
  }
  const summary='id name mediaType releaseYear description image averageStars itemVersion creators { id firstName lastName } genres { id name }';
  // Discover the acronym field name and the version scalar from the deployed schema.
  let schemaPromise;
  async function schema() {
    if(!schemaPromise) schemaPromise=graphql(`query FrontendSchema { book: __type(name:"BookDetailsDocument") { fields { name } } update: __type(name:"UpdateItemInput") { inputFields { name type { name ofType { name } } } } }`).then(d=>({isbn:d.book?.fields?.find(x=>x.name.toLowerCase()==='isbn')?.name||'isbn',version:d.update?.inputFields?.find(x=>x.name==='expectedVersion')?.type?.ofType?.name||'Long'})).catch(e=>{schemaPromise=null;throw e;});
    return schemaPromise;
  }
  const id=positiveId;
  const read=(service,path,opts={})=>request(service,path,opts);
  const write=(service,path,method,body)=>request(service,path,{method,body});
  return {
    request,graphql,
    profile:()=>write('user','/api/v1/auth/profile','POST'), me:()=>read('user','/api/v1/auth/me'),
    updateProfile:body=>write('user','/api/v1/users/me','PUT',body),
    users:()=>read('user','/api/v1/users'), user:userId=>read('user',`/api/v1/users/${id(userId)}`),
    updateUser:(userId,body)=>write('user',`/api/v1/users/${id(userId)}`,'PUT',body), deactivate:userId=>write('user',`/api/v1/users/${id(userId)}`,'DELETE'),
    // Use the same filter and search for every page of a result set.
    page:async(afterId=null,take=20,mediaType='all',search='')=>(await graphql(`query Browse($afterId:Int,$take:Int!,$mediaType:String,$search:String){itemsPage(afterId:$afterId,take:$take,mediaType:$mediaType,search:$search){items{${summary}} hasMore nextAfterId}}`,{afterId,take,mediaType:mediaType==='all'?null:mediaType,search:search.trim()||null})).itemsPage,
    item:async(itemId)=>{const s=await schema(); if(!/^[_A-Za-z][_0-9A-Za-z]*$/.test(s.isbn)) throw new Error('Invalid GraphQL field.'); return (await graphql(`query Item($id:Int!){itemById(id:$id){${summary} reviewSummary language{id name} publisher{id name} tags{id name} reviews{id noOfStars text} bookDetails{isbn:${s.isbn} noOfPages version} boardgameDetails{noOfPlayers playTime ageGroup}}}`,{id:id(itemId)})).itemById;},
    lookups:async()=> (await graphql('query Lookups {catalogLookups{languages{id name} publishers{id name} creators{id name} genres{id name} tags{id name}}}',{},true)).catalogLookups,
    addItem:async(input)=>(await graphql('mutation Add($input:CatalogItemInput!){addItem(input:$input){id name version isDeleted}}',{input},true)).addItem,
    updateItem:async(input)=>(await graphql('mutation Update($input:UpdateItemInput!){updateItem(input:$input){id name version isDeleted}}',{input},true)).updateItem,
    deleteItem:async(itemId,expectedVersion)=>{const s=await schema(); if(!/^[_A-Za-z][_0-9A-Za-z]*$/.test(s.version)) throw new Error('Invalid version scalar.');return (await graphql(`mutation Delete($id:Int!,$version:${s.version}!){deleteItem(id:$id,expectedVersion:$version){id name version isDeleted}}`,{id:id(itemId),version:expectedVersion},true)).deleteItem;},
    inventory:(itemId)=>read('loan',itemId==null?'/api/v1/inventory':`/api/v1/inventory/item/${id(itemId)}`,{auth:false}),
    addCopy:body=>write('loan','/api/v1/inventory','POST',body), updateCopy:(copyId,body)=>write('loan',`/api/v1/inventory/${id(copyId)}`,'PUT',body),deleteCopy:copyId=>write('loan',`/api/v1/inventory/${id(copyId)}`,'DELETE'),
    loans:()=>read('loan','/api/v1/loans'), borrow:(itemId,loanerId,inventoryId)=>write('loan','/api/v1/loans','POST',{itemId:id(itemId),loanerId:id(loanerId),...(inventoryId?{inventoryId:id(inventoryId)}:{})}),returnLoan:loanId=>write('loan',`/api/v1/loans/${id(loanId)}/return`,'POST'),
    fines:()=>read('loan','/api/v1/fines'),payFine:fineId=>write('loan',`/api/v1/fines/${id(fineId)}/pay`,'POST'),
    reservations:()=>read('reservation','/api/v1/reservations',{empty404:true}),reserve:(itemId,userId)=>write('reservation','/api/v1/reservations','POST',{item:id(itemId),userId:id(userId)}),cancelReservation:reservationId=>write('reservation',`/api/v1/reservations/${id(reservationId)}`,'DELETE'),
    recommendations:(userId,count=5)=>read('recommendation',`/api/v1/recommendations/${id(userId)}?count=${Math.max(1,Math.min(20,Number(count)||5))}`,{timeout:170000}),
    loanSnapshots:()=>read('loan','/api/v1/catalogitems'),reservationSnapshots:()=>read('reservation','/api/v1/items'),reservationInventory:()=>read('reservation',config.mode==='compose'?'/api/v1/inventory':'/api/v1/reservation/inventory')
  };
}
