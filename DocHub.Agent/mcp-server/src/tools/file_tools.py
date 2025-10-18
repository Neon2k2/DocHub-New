"""
File tools for DocHub MCP Server
"""

import json
import shutil
from typing import Dict, Any, List
from pathlib import Path
from mcp.types import Tool, TextContent
from clients.dochub_client import DocHubClient
from utils.config import Config
from utils.logger import setup_logger

logger = setup_logger(__name__)

class FileTools:
    """MCP tools for file operations"""
    
    def __init__(self, dochub_client: DocHubClient, config: Config):
        self.client = dochub_client
        self.config = config
    
    def get_tools(self) -> Dict[str, Tool]:
        """Get all file tools"""
        return {
            "read_file_from_system": Tool(
                name="read_file_from_system",
                description="Read file content from user's system",
                inputSchema={
                    "type": "object",
                    "properties": {
                        "file_path": {"type": "string", "description": "Path to file to read"},
                        "max_size_kb": {"type": "integer", "description": "Maximum file size in KB (optional, defaults to 1000)"}
                    },
                    "required": ["file_path"]
                }
            ),
            "upload_file_to_dochub": Tool(
                name="upload_file_to_dochub",
                description="Upload file to DocHub system",
                inputSchema={
                    "type": "object",
                    "properties": {
                        "token": {"type": "string", "description": "JWT authentication token"},
                        "file_path": {"type": "string", "description": "Path to file to upload"},
                        "file_type": {"type": "string", "description": "Type of file (template, signature, attachment, excel)", "default": "attachment"}
                    },
                    "required": ["token", "file_path"]
                }
            ),
            "list_user_files": Tool(
                name="list_user_files",
                description="List user's files in DocHub",
                inputSchema={
                    "type": "object",
                    "properties": {
                        "token": {"type": "string", "description": "JWT authentication token"},
                        "file_type": {"type": "string", "description": "Filter by file type (optional)"}
                    },
                    "required": ["token"]
                }
            ),
            "download_file_from_dochub": Tool(
                name="download_file_from_dochub",
                description="Download file from DocHub to local system",
                inputSchema={
                    "type": "object",
                    "properties": {
                        "token": {"type": "string", "description": "JWT authentication token"},
                        "file_id": {"type": "string", "description": "File ID in DocHub"},
                        "download_path": {"type": "string", "description": "Local path to save file (optional)"}
                    },
                    "required": ["token", "file_id"]
                }
            ),
            "get_file_info": Tool(
                name="get_file_info",
                description="Get information about a file in DocHub",
                inputSchema={
                    "type": "object",
                    "properties": {
                        "token": {"type": "string", "description": "JWT authentication token"},
                        "file_id": {"type": "string", "description": "File ID in DocHub"}
                    },
                    "required": ["token", "file_id"]
                }
            )
        }
    
    async def read_file_from_system(self, args: Dict[str, Any]) -> str:
        """Read file content from user's system"""
        try:
            file_path = args["file_path"]
            max_size_kb = args.get("max_size_kb", 1000)
            
            # Check if file exists
            if not Path(file_path).exists():
                return f"Error: File not found at {file_path}"
            
            # Check file size
            file_size = Path(file_path).stat().st_size
            max_size_bytes = max_size_kb * 1024
            
            if file_size > max_size_bytes:
                return f"Error: File too large ({file_size} bytes). Maximum allowed: {max_size_bytes} bytes"
            
            # Read file content
            try:
                with open(file_path, 'r', encoding='utf-8') as f:
                    content = f.read()
                
                return f"File content ({file_size} bytes):\n{content}"
                
            except UnicodeDecodeError:
                # Try reading as binary
                with open(file_path, 'rb') as f:
                    content = f.read()
                
                return f"Binary file content ({file_size} bytes):\n{content[:500]}..." if len(content) > 500 else f"Binary file content ({file_size} bytes):\n{content}"
            
        except Exception as e:
            logger.error(f"Error reading file: {str(e)}")
            return f"Error reading file: {str(e)}"
    
    async def upload_file_to_dochub(self, args: Dict[str, Any]) -> str:
        """Upload file to DocHub"""
        try:
            token = args["token"]
            file_path = args["file_path"]
            file_type = args.get("file_type", "attachment")
            
            # Check if file exists
            if not Path(file_path).exists():
                return f"Error: File not found at {file_path}"
            
            # Check file type
            if not self.config.is_allowed_file_type(file_path):
                return f"Error: File type not allowed. Allowed types: {', '.join(self.config.ALLOWED_FILE_TYPES)}"
            
            # Check file size
            file_size = Path(file_path).stat().st_size
            max_size = self.config.get_max_file_size_bytes()
            
            if file_size > max_size:
                return f"Error: File too large ({file_size} bytes). Maximum allowed: {max_size} bytes"
            
            # Upload file
            result = await self.client.upload_file(token, file_path, file_type)
            
            file_id = result.get("id", "unknown")
            file_name = Path(file_path).name
            
            return f"File uploaded successfully. File ID: {file_id}, Name: {file_name}, Type: {file_type}"
            
        except Exception as e:
            logger.error(f"Error uploading file: {str(e)}")
            return f"Error uploading file: {str(e)}"
    
    async def list_user_files(self, args: Dict[str, Any]) -> str:
        """List user's files"""
        try:
            token = args["token"]
            file_type = args.get("file_type")
            
            result = await self.client.list_files(token)
            
            if isinstance(result, list):
                files = result
                if file_type:
                    files = [f for f in files if f.get('type', '').lower() == file_type.lower()]
                
                files_summary = f"Found {len(files)} files"
                if file_type:
                    files_summary += f" of type '{file_type}'"
                files_summary += ":\n"
                
                for file_info in files[:20]:  # Show first 20
                    file_id = file_info.get('id', 'unknown')
                    file_name = file_info.get('name', 'Unnamed')
                    file_type_info = file_info.get('type', 'unknown')
                    file_size = file_info.get('size', 0)
                    created_at = file_info.get('createdAt', 'unknown')
                    
                    files_summary += f"- {file_name} (ID: {file_id}, Type: {file_type_info}, Size: {file_size} bytes, Created: {created_at})\n"
                
                if len(files) > 20:
                    files_summary += f"... and {len(files) - 20} more files"
                
                return files_summary
            else:
                return f"Files: {result}"
            
        except Exception as e:
            logger.error(f"Error listing files: {str(e)}")
            return f"Error listing files: {str(e)}"
    
    async def download_file_from_dochub(self, args: Dict[str, Any]) -> str:
        """Download file from DocHub"""
        try:
            token = args["token"]
            file_id = args["file_id"]
            download_path = args.get("download_path")
            
            # Download file content
            file_content = await self.client.download_file(token, file_id)
            
            # Determine download path
            if not download_path:
                download_path = Path(self.config.TEMP_FILE_PATH) / f"downloaded_{file_id}"
            else:
                download_path = Path(download_path)
            
            # Ensure directory exists
            download_path.parent.mkdir(parents=True, exist_ok=True)
            
            # Write file
            with open(download_path, 'wb') as f:
                f.write(file_content)
            
            return f"File downloaded successfully to: {download_path.absolute()}"
            
        except Exception as e:
            logger.error(f"Error downloading file: {str(e)}")
            return f"Error downloading file: {str(e)}"
    
    async def get_file_info(self, args: Dict[str, Any]) -> str:
        """Get file information"""
        try:
            token = args["token"]
            file_id = args["file_id"]
            
            # Get file list and find the specific file
            result = await self.client.list_files(token)
            
            if isinstance(result, list):
                file_info = next((f for f in result if f.get('id') == file_id), None)
                
                if file_info:
                    info = f"File Information:\n"
                    info += f"ID: {file_info.get('id', 'unknown')}\n"
                    info += f"Name: {file_info.get('name', 'unknown')}\n"
                    info += f"Type: {file_info.get('type', 'unknown')}\n"
                    info += f"Size: {file_info.get('size', 0)} bytes\n"
                    info += f"Created: {file_info.get('createdAt', 'unknown')}\n"
                    info += f"Updated: {file_info.get('updatedAt', 'unknown')}\n"
                    
                    if file_info.get('description'):
                        info += f"Description: {file_info.get('description')}\n"
                    
                    return info
                else:
                    return f"File with ID {file_id} not found"
            else:
                return f"Error retrieving file information: {result}"
            
        except Exception as e:
            logger.error(f"Error getting file info: {str(e)}")
            return f"Error getting file info: {str(e)}"

