export function configuration(env = {}) {
  const compose = env.VITE_API_MODE === 'compose';
  const gateway = env.VITE_API_GATEWAY_URL || 'http://localhost:30080';
  const clean = value => value.replace(/\/+$/, '');
  return {
    mode: compose ? 'compose' : 'gateway',
    bases: Object.fromEntries(Object.entries({catalog:env.VITE_CATALOG_URL||'http://localhost:18081',loan:env.VITE_LOAN_URL||'http://localhost:18082',reservation:env.VITE_RESERVATION_URL||'http://localhost:18083',user:env.VITE_USER_URL||'http://localhost:18084',recommendation:env.VITE_RECOMMENDATION_URL||'http://localhost:18085'}).map(([k,v])=>[k,clean(compose?v:gateway)])),
    keycloak:{url:clean(env.VITE_KEYCLOAK_URL||(compose?'http://localhost:8081':'http://localhost:30086')),realm:env.VITE_KEYCLOAK_REALM||'Library',clientId:env.VITE_KEYCLOAK_CLIENT_ID||'library-frontend'}
  };
}
