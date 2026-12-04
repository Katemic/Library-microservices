import {test} from 'node:test';
import assert from 'node:assert/strict';
import {configuration} from '../src/config.js';
import {createApi,ApiError} from '../src/api.js';
import {createSession} from '../src/session.js';
const json=(value,status=200)=>new Response(JSON.stringify(value),{status,headers:{'Content-Type':'application/json'}});
function harness(responses=[]){const calls=[];const api=createApi(configuration(),{accessToken:async()=> 'test-token'},async(url,options)=>{calls.push({url,...options,body:options.body&&JSON.parse(options.body)});return responses.shift()||json({});});return {api,calls};}
test('gateway and compose have different destinations',()=>{assert.equal(configuration().bases.loan,'http://localhost:30080');assert.equal(configuration({VITE_API_MODE:'compose'}).bases.loan,'http://localhost:18082');assert.equal(configuration({VITE_API_MODE:'compose'}).keycloak.url,'http://localhost:8081');});
test('profile registration uses authenticated POST without client identity in body',async()=>{const {api,calls}=harness();await api.profile();assert.equal(calls[0].url,'http://localhost:30080/api/v1/auth/profile');assert.equal(calls[0].method,'POST');assert.equal(calls[0].body,undefined);assert.equal(calls[0].headers.Authorization,'Bearer test-token');});
test('borrow and reserve use exact backend DTOs and versioned routes',async()=>{const {api,calls}=harness();await api.borrow(39,42,2);await api.reserve(39,42);assert.deepEqual(calls[0].body,{itemId:39,loanerId:42,inventoryId:2});assert.deepEqual(calls[1].body,{item:39,userId:42});assert.match(calls[0].url,/\/api\/v1\/loans$/);assert.match(calls[1].url,/\/api\/v1\/reservations$/);assert.throws(()=>api.reserve(39,0));});
test('public graphql and inventory requests omit bearer header',async()=>{const {api,calls}=harness([json({data:{itemsPage:{items:[],hasMore:false}}}),json([])]);await api.page(12);await api.inventory(39);assert.deepEqual(calls[0].body.variables,{afterId:12,take:20,mediaType:null,search:null});assert.equal(calls[0].headers.Authorization,undefined);assert.equal(calls[1].headers.Authorization,undefined);});
test('empty reservation list 404 is normalized, 403 is not',async()=>{const {api}=harness([json({},404),json({},403)]);assert.deepEqual(await api.reservations(),[]);await assert.rejects(api.reservations(),e=>e instanceof ApiError&&e.status===403);});
test('GraphQL authorization error with HTTP 200 is a failure',async()=>{const {api}=harness([json({data:null,errors:[{message:'Denied',extensions:{code:'AUTH_NOT_AUTHORIZED'}}]})]);await assert.rejects(api.lookups(),e=>e.status===403);});
test('204 deletion response succeeds',async()=>{const {api}=harness([new Response(null,{status:204})]);assert.equal(await api.deactivate(2),null);});
test('recommendations and snapshots use correct routes',async()=>{const {api,calls}=harness();await api.recommendations(42,5);await api.reservationInventory();assert.match(calls[0].url,/recommendations\/42\?count=5$/);assert.match(calls[1].url,/\/api\/v1\/reservation\/inventory$/);});
test('provisioning forces token refresh before validating identity',async()=>{const order=[];const kc={authenticated:true,token:'initial',tokenParsed:{},updateToken:async(min)=>{order.push(`refresh:${min}`);kc.token='fresh';kc.tokenParsed.library_user_id=42;}};const session=createSession(kc);const profile=await session.provision({profile:async()=>{order.push('profile');return{id:42,keycloakSubject:'subject',isActive:true,refreshRequired:true};},me:async()=>{order.push('me');return{userId:'subject',libraryUserId:42,authenticated:true,isAdmin:false};}});assert.deepEqual(order,['profile','refresh:-1','me']);assert.equal(profile.id,42);assert.equal(await session.accessToken(),'fresh');});
test('missing ID after refresh blocks session and allows retry',async()=>{const kc={authenticated:true,tokenParsed:{},updateToken:async()=>{}};const session=createSession(kc);const api={profile:async()=>({id:42,keycloakSubject:'subject',isActive:true,refreshRequired:true}),me:async()=>({userId:'subject',libraryUserId:42,authenticated:true})};await assert.rejects(session.provision(api),/not in the refreshed token/);kc.tokenParsed.library_user_id=42;assert.equal((await session.provision(api)).id,42);});
test('mismatched identity cannot finish provisioning',async()=>{const session=createSession({authenticated:true,tokenParsed:{library_user_id:42},updateToken:async()=>{}});await assert.rejects(session.provision({profile:async()=>({id:42,keycloakSubject:'a',isActive:true}),me:async()=>({libraryUserId:42,userId:'b',authenticated:true})}),/do not match/);});

test('category filter and search are sent to GraphQL before paging',async()=>{
  const {api,calls}=harness([json({data:{itemsPage:{items:[{id:39,mediaType:'boardgame',name:'Castle Traders'}],hasMore:true,nextAfterId:39}}}),json({data:{itemsPage:{items:[],hasMore:false,nextAfterId:null}}})]);
  const first=await api.page(null,20,'boardgame',' Castle ');
  assert.equal(first.items[0].name,'Castle Traders');
  await api.page(first.nextAfterId,20,'boardgame',' Castle ');
  assert.match(calls[0].body.query,/mediaType:\$mediaType,search:\$search/);
  assert.deepEqual(calls[0].body.variables,{afterId:null,take:20,mediaType:'boardgame',search:'Castle'});
  assert.deepEqual(calls[1].body.variables,{afterId:39,take:20,mediaType:'boardgame',search:'Castle'});
});
