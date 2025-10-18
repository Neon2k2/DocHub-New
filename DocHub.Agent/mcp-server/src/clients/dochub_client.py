"""
DocHub API client for MCP Server
"""

import httpx
import json
from typing import Dict, Any, Optional, List
from pathlib import Path
from utils.config import Config
from utils.logger import setup_logger
from auth.jwt_handler import JWTHandler

logger = setup_logger(__name__)

class DocHubClient:
    """Client for interacting with DocHub.ER API"""
    
    def __init__(self, config: Config, jwt_handler: JWTHandler):
        self.config = config
        self.jwt_handler = jwt_handler
        self.base_url = config.DOCHUB_API_URL
        self.timeout = 30.0
    
    async def _make_request(
        self,
        method: str,
        endpoint: str,
        token: str,
        data: Optional[Dict[str, Any]] = None,
        files: Optional[Dict[str, Any]] = None,
        params: Optional[Dict[str, Any]] = None
    ) -> Dict[str, Any]:
        """Make HTTP request to DocHub API"""
        
        url = f"{self.base_url}{endpoint}"
        headers = self.jwt_handler.get_auth_headers(token)
        
        # Remove Content-Type for file uploads
        if files:
            headers.pop('Content-Type', None)
        
        try:
            async with httpx.AsyncClient(timeout=self.timeout) as client:
                if method.upper() == 'GET':
                    response = await client.get(url, headers=headers, params=params)
                elif method.upper() == 'POST':
                    if files:
                        response = await client.post(url, headers=headers, data=data, files=files)
                    else:
                        response = await client.post(url, headers=headers, json=data)
                elif method.upper() == 'PUT':
                    response = await client.put(url, headers=headers, json=data)
                elif method.upper() == 'DELETE':
                    response = await client.delete(url, headers=headers)
                else:
                    raise ValueError(f"Unsupported HTTP method: {method}")
                
                response.raise_for_status()
                
                # Handle different response types
                if response.headers.get('content-type', '').startswith('application/json'):
                    return response.json()
                else:
                    return {'content': response.text, 'status_code': response.status_code}
                    
        except httpx.HTTPStatusError as e:
            logger.error(f"HTTP error {e.response.status_code}: {e.response.text}")
            raise Exception(f"API request failed: {e.response.status_code} - {e.response.text}")
        except httpx.RequestError as e:
            logger.error(f"Request error: {str(e)}")
            raise Exception(f"Network error: {str(e)}")
    
    # Authentication endpoints
    async def login(self, email: str, password: str) -> Dict[str, Any]:
        """Login to DocHub and get JWT token"""
        data = {
            'emailOrUsername': email,
            'password': password
        }
        return await self._make_request('POST', '/Authentication/login', '', data=data)
    
    async def refresh_token(self, refresh_token: str) -> Dict[str, Any]:
        """Refresh JWT token"""
        data = {'refreshToken': refresh_token}
        return await self._make_request('POST', '/Authentication/refresh', '', data=data)
    
    # Email endpoints
    async def send_email(self, token: str, email_data: Dict[str, Any]) -> Dict[str, Any]:
        """Send email"""
        return await self._make_request('POST', '/Email/send', token, data=email_data)
    
    async def send_bulk_emails(self, token: str, bulk_data: Dict[str, Any]) -> Dict[str, Any]:
        """Send bulk emails"""
        return await self._make_request('POST', '/Email/send-bulk', token, data=bulk_data)
    
    async def get_email_status(self, token: str, job_id: str) -> Dict[str, Any]:
        """Get email job status"""
        return await self._make_request('GET', f'/Email/status/{job_id}', token)
    
    async def get_email_history(self, token: str) -> Dict[str, Any]:
        """Get email history"""
        return await self._make_request('GET', '/Email/history', token)
    
    # Document endpoints
    async def generate_document(self, token: str, doc_data: Dict[str, Any]) -> Dict[str, Any]:
        """Generate document"""
        return await self._make_request('POST', '/Document/generate', token, data=doc_data)
    
    async def get_templates(self, token: str) -> Dict[str, Any]:
        """Get document templates"""
        return await self._make_request('GET', '/Document/templates', token)
    
    async def upload_template(self, token: str, file_path: str) -> Dict[str, Any]:
        """Upload document template"""
        with open(file_path, 'rb') as f:
            files = {'file': (Path(file_path).name, f, 'application/vnd.openxmlformats-officedocument.wordprocessingml.document')}
            return await self._make_request('POST', '/Document/upload-template', token, files=files)
    
    # Excel endpoints
    async def upload_excel(self, token: str, file_path: str) -> Dict[str, Any]:
        """Upload Excel file"""
        with open(file_path, 'rb') as f:
            files = {'file': (Path(file_path).name, f, 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet')}
            return await self._make_request('POST', '/Excel/upload', token, files=files)
    
    async def process_excel(self, token: str, excel_id: str, letter_type_id: str) -> Dict[str, Any]:
        """Process Excel data"""
        data = {
            'excelUploadId': excel_id,
            'letterTypeDefinitionId': letter_type_id
        }
        return await self._make_request('POST', '/Excel/process', token, data=data)
    
    async def get_excel_data(self, token: str, excel_id: str) -> Dict[str, Any]:
        """Get processed Excel data"""
        return await self._make_request('GET', f'/Excel/data/{excel_id}', token)
    
    # File endpoints
    async def upload_file(self, token: str, file_path: str, file_type: str = 'attachment') -> Dict[str, Any]:
        """Upload file to DocHub"""
        with open(file_path, 'rb') as f:
            files = {'file': (Path(file_path).name, f)}
            data = {'type': file_type}
            return await self._make_request('POST', '/File/upload', token, data=data, files=files)
    
    async def download_file(self, token: str, file_id: str) -> bytes:
        """Download file from DocHub"""
        url = f"{self.base_url}/File/download/{file_id}"
        headers = self.jwt_handler.get_auth_headers(token)
        
        async with httpx.AsyncClient(timeout=self.timeout) as client:
            response = await client.get(url, headers=headers)
            response.raise_for_status()
            return response.content
    
    async def list_files(self, token: str) -> Dict[str, Any]:
        """List user files"""
        return await self._make_request('GET', '/File/list', token)
    
    # Tab/Letter Type endpoints
    async def get_tabs(self, token: str) -> Dict[str, Any]:
        """Get available tabs/letter types"""
        return await self._make_request('GET', '/Tab/tabs', token)
    
    # Signature endpoints
    async def list_signatures(self, token: str) -> Dict[str, Any]:
        """List user signatures"""
        return await self._make_request('GET', '/Signature/list', token)
    
    async def upload_signature(self, token: str, file_path: str) -> Dict[str, Any]:
        """Upload signature image"""
        with open(file_path, 'rb') as f:
            files = {'file': (Path(file_path).name, f)}
            return await self._make_request('POST', '/Signature/upload', token, files=files)
    
    # Dashboard endpoints
    async def get_dashboard_data(self, token: str) -> Dict[str, Any]:
        """Get dashboard data"""
        return await self._make_request('GET', '/Dashboard/data', token)
    
    async def get_analytics(self, token: str) -> Dict[str, Any]:
        """Get analytics data"""
        return await self._make_request('GET', '/Dashboard/analytics', token)
    
    # User management endpoints (Admin only)
    async def list_users(self, token: str) -> Dict[str, Any]:
        """List users (Admin only)"""
        return await self._make_request('GET', '/UserManagement/users', token)
    
    async def create_user(self, token: str, user_data: Dict[str, Any]) -> Dict[str, Any]:
        """Create user (Admin only)"""
        return await self._make_request('POST', '/UserManagement/users', token, data=user_data)

